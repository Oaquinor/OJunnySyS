#requires -Version 7.0
[CmdletBinding()]
param(
    [Parameter(Mandatory)]
    [ValidateSet('Backup', 'Restore')]
    [string] $Mode,

    [Parameter(Mandatory)]
    [ValidateNotNullOrEmpty()]
    [string] $BackupPath,

    [string] $TargetDatabase,
    [string] $MySqlBinPath
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

if (-not ('OJunnySyS.LimitedReadStream' -as [type])) {
    Add-Type -TypeDefinition @'
using System;
using System.IO;
namespace OJunnySyS {
    public sealed class LimitedReadStream : Stream {
        private readonly Stream inner;
        private long remaining;
        public LimitedReadStream(Stream inner, long length) { this.inner = inner; remaining = length; }
        public override bool CanRead => inner.CanRead;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
        public override int Read(byte[] buffer, int offset, int count) {
            if (remaining == 0) return 0;
            int read = inner.Read(buffer, offset, (int)Math.Min(count, remaining));
            remaining -= read;
            return read;
        }
        public override void Flush() { }
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
        protected override void Dispose(bool disposing) { if (disposing) inner.Dispose(); base.Dispose(disposing); }
    }
}
'@
}

$script:Header = [System.Text.Encoding]::ASCII.GetBytes('OJDBAK01')
$script:HeaderLength = 40
$script:TagLength = 32
$script:ChunkSize = 1024 * 1024
$script:Info = [System.Text.Encoding]::UTF8.GetBytes('OJunnySyS MySQL backup format v1')

function Get-MySqlExecutable([string] $Name) {
    if ($MySqlBinPath) {
        $candidate = Join-Path $MySqlBinPath "$Name.exe"
        if (Test-Path -LiteralPath $candidate -PathType Leaf) { return (Resolve-Path -LiteralPath $candidate).Path }
        $candidate = Join-Path $MySqlBinPath $Name
        if (Test-Path -LiteralPath $candidate -PathType Leaf) { return (Resolve-Path -LiteralPath $candidate).Path }
    }

    $command = Get-Command "$Name.exe", $Name -ErrorAction SilentlyContinue | Select-Object -First 1
    if ($command) { return $command.Source }
    throw "No se encontró $Name. Instálalo o indica -MySqlBinPath."
}

function Get-RequiredEnvironment([string] $Name) {
    $value = [Environment]::GetEnvironmentVariable($Name)
    if ([string]::IsNullOrWhiteSpace($value)) { throw "Define la variable de entorno $Name." }
    return $value
}

function Protect-TemporaryFile([string] $Path) {
    if ($IsWindows) {
        $acl = Get-Acl -LiteralPath $Path
        $acl.SetAccessRuleProtection($true, $false)
        foreach ($rule in @($acl.Access)) { [void]$acl.RemoveAccessRuleSpecific($rule) }
        $identity = [System.Security.Principal.WindowsIdentity]::GetCurrent().Name
        $access = [System.Security.AccessControl.FileSystemAccessRule]::new(
            $identity,
            [System.Security.AccessControl.FileSystemRights]::FullControl,
            [System.Security.AccessControl.AccessControlType]::Allow)
        [void]$acl.AddAccessRule($access)
        Set-Acl -LiteralPath $Path -AclObject $acl
    }
    else {
        [System.IO.File]::SetUnixFileMode(
            $Path,
            [System.IO.UnixFileMode]::UserRead -bor [System.IO.UnixFileMode]::UserWrite)
    }
}

function ConvertTo-OptionFileValue([string] $Value) {
    return '"' + $Value.Replace('\', '\\').Replace('"', '\"').Replace("`r", '\r').Replace("`n", '\n') + '"'
}

function New-MySqlOptionsFile {
    $server = [Environment]::GetEnvironmentVariable('MYSQL_HOST')
    if ([string]::IsNullOrWhiteSpace($server)) { $server = '127.0.0.1' }
    $portText = [Environment]::GetEnvironmentVariable('MYSQL_PORT')
    if ([string]::IsNullOrWhiteSpace($portText)) { $portText = '3306' }
    $port = 0
    if (-not [int]::TryParse($portText, [ref]$port) -or $port -lt 1 -or $port -gt 65535) {
        throw 'MYSQL_PORT debe ser un puerto TCP válido.'
    }

    $user = Get-RequiredEnvironment 'MYSQL_USER'
    $password = [Environment]::GetEnvironmentVariable('MYSQL_PASSWORD')
    if ($null -eq $password) { throw 'Define la variable de entorno MYSQL_PASSWORD (puede estar vacía).' }

    $path = Join-Path ([System.IO.Path]::GetTempPath()) "ojunnysys-mysql-$([guid]::NewGuid().ToString('N')).cnf"
    $contents = "[client]`nhost=$(ConvertTo-OptionFileValue $server)`nport=$port`nuser=$(ConvertTo-OptionFileValue $user)`npassword=$(ConvertTo-OptionFileValue $password)`nprotocol=tcp`n"
    $secureFile = [System.IO.File]::Open($path, [System.IO.FileMode]::CreateNew, [System.IO.FileAccess]::Write, [System.IO.FileShare]::None)
    $secureFile.Dispose()
    Protect-TemporaryFile $path
    [System.IO.File]::WriteAllText($path, $contents, [System.Text.UTF8Encoding]::new($false))
    return $path
}

function New-MySqlProcess([string] $Executable, [string[]] $Arguments, [string] $OptionsFile) {
    $start = [System.Diagnostics.ProcessStartInfo]::new()
    $start.FileName = $Executable
    $start.UseShellExecute = $false
    $start.RedirectStandardError = $true
    $start.RedirectStandardOutput = $true
    $start.RedirectStandardInput = $true
    [void]$start.ArgumentList.Add("--defaults-extra-file=$OptionsFile")
    foreach ($argument in $Arguments) { [void]$start.ArgumentList.Add($argument) }
    $process = [System.Diagnostics.Process]::new()
    $process.StartInfo = $start
    return $process
}

function Get-BackupKeys([byte[]] $Salt) {
    $encodedKey = Get-RequiredEnvironment 'OJUNNYSYS_BACKUP_KEY'
    try { $masterKey = [Convert]::FromBase64String($encodedKey) }
    catch { throw 'OJUNNYSYS_BACKUP_KEY debe contener una clave Base64 válida de 32 bytes.' }
    if ($masterKey.Length -ne 32) { throw 'OJUNNYSYS_BACKUP_KEY debe contener exactamente 32 bytes aleatorios codificados en Base64.' }
    $material = [System.Security.Cryptography.HKDF]::DeriveKey(
        [System.Security.Cryptography.HashAlgorithmName]::SHA256,
        $masterKey,
        64,
        $Salt,
        $script:Info)
    return @{
        Encryption = [byte[]]$material[0..31]
        Authentication = [byte[]]$material[32..63]
    }
}

function New-Aes([byte[]] $Key, [byte[]] $Iv) {
    $aes = [System.Security.Cryptography.Aes]::Create()
    $aes.KeySize = 256
    $aes.BlockSize = 128
    $aes.Mode = [System.Security.Cryptography.CipherMode]::CBC
    $aes.Padding = [System.Security.Cryptography.PaddingMode]::PKCS7
    $aes.Key = $Key
    $aes.IV = $Iv
    return $aes
}

function Get-AuthenticatedTag([string] $Path, [byte[]] $Key, [long] $Length) {
    $hash = [System.Security.Cryptography.IncrementalHash]::CreateHMAC(
        [System.Security.Cryptography.HashAlgorithmName]::SHA256, $Key)
    $input = [System.IO.File]::OpenRead($Path)
    try {
        $buffer = [byte[]]::new($script:ChunkSize)
        $remaining = $Length
        while ($remaining -gt 0) {
            $requested = [int][Math]::Min($buffer.Length, $remaining)
            $read = $input.Read($buffer, 0, $requested)
            if ($read -le 0) { throw 'El respaldo terminó antes de completar la verificación.' }
            $hash.AppendData($buffer, 0, $read)
            $remaining -= $read
        }
        return $hash.GetHashAndReset()
    }
    finally {
        $input.Dispose()
        $hash.Dispose()
    }
}

function Invoke-Backup([string] $OptionsFile, [string] $Database, [string] $DumpPath) {
    $executable = Get-MySqlExecutable 'mysqldump'
    $temporaryPath = "$DumpPath.partial-$([guid]::NewGuid().ToString('N'))"
    $salt = [byte[]]::new(16)
    $iv = [byte[]]::new(16)
    [System.Security.Cryptography.RandomNumberGenerator]::Fill($salt)
    [System.Security.Cryptography.RandomNumberGenerator]::Fill($iv)
    $keys = Get-BackupKeys $salt
    $aes = New-Aes $keys.Encryption $iv
    $process = New-MySqlProcess $executable @('--single-transaction', '--routines', '--events', '--triggers', '--hex-blob', '--no-create-db', $Database) $OptionsFile

    try {
        $directory = [System.IO.Path]::GetDirectoryName($temporaryPath)
        if ($directory) { [void][System.IO.Directory]::CreateDirectory($directory) }
        $file = [System.IO.File]::Open($temporaryPath, [System.IO.FileMode]::CreateNew, [System.IO.FileAccess]::ReadWrite, [System.IO.FileShare]::None)
        try {
            $file.Write($script:Header, 0, $script:Header.Length)
            $file.Write($salt, 0, $salt.Length)
            $file.Write($iv, 0, $iv.Length)
            if (-not $process.Start()) { throw 'No se pudo iniciar mysqldump.' }
            $stderrTask = $process.StandardError.ReadToEndAsync()
            $encryptor = $aes.CreateEncryptor()
            $crypto = [System.Security.Cryptography.CryptoStream]::new($file, $encryptor, [System.Security.Cryptography.CryptoStreamMode]::Write, $true)
            try { $process.StandardOutput.BaseStream.CopyTo($crypto, $script:ChunkSize) }
            finally { $crypto.FlushFinalBlock(); $crypto.Dispose(); $encryptor.Dispose() }
            $process.WaitForExit()
            $stderr = $stderrTask.GetAwaiter().GetResult()
            if ($process.ExitCode -ne 0) { throw "mysqldump terminó con código $($process.ExitCode): $stderr" }
            $file.Flush($true)
        }
        finally { $file.Dispose() }

        $tag = Get-AuthenticatedTag $temporaryPath $keys.Authentication ([System.IO.FileInfo]::new($temporaryPath).Length)
        $append = [System.IO.File]::Open($temporaryPath, [System.IO.FileMode]::Append, [System.IO.FileAccess]::Write, [System.IO.FileShare]::None)
        try { $append.Write($tag, 0, $tag.Length); $append.Flush($true) }
        finally { $append.Dispose() }

        if (Test-Path -LiteralPath $DumpPath) { throw "El archivo de respaldo ya existe: $DumpPath" }
        [System.IO.File]::Move($temporaryPath, $DumpPath)
        Write-Output "Respaldo cifrado y autenticado creado: $DumpPath"
    }
    finally {
        $aes.Dispose()
        $process.Dispose()
        if (Test-Path -LiteralPath $temporaryPath) { Remove-Item -LiteralPath $temporaryPath -Force }
    }
}

function Assert-Backup([string] $Path) {
    $info = [System.IO.FileInfo]::new($Path)
    if (-not $info.Exists -or $info.Length -le ($script:HeaderLength + $script:TagLength + 16)) {
        throw 'El archivo no existe, está truncado o no es un respaldo OJunnySyS.'
    }
    $file = [System.IO.File]::OpenRead($Path)
    try {
        $header = [byte[]]::new($script:HeaderLength)
        if ($file.Read($header, 0, $header.Length) -ne $header.Length) { throw 'Encabezado de respaldo incompleto.' }
        for ($index = 0; $index -lt $script:Header.Length; $index++) {
            if ($header[$index] -ne $script:Header[$index]) { throw 'Formato de respaldo desconocido.' }
        }
        $salt = [byte[]]::new(16); [Array]::Copy($header, 8, $salt, 0, 16)
        $iv = [byte[]]::new(16); [Array]::Copy($header, 24, $iv, 0, 16)
        $keys = Get-BackupKeys $salt
        $signedLength = $info.Length - $script:TagLength
        [byte[]]$expectedTag = Get-AuthenticatedTag $Path $keys.Authentication $signedLength
        $file.Position = $signedLength
        $actualTag = [byte[]]::new($script:TagLength)
        $tagRead = $file.Read($actualTag, 0, $actualTag.Length)
        $difference = $tagRead -bxor $actualTag.Length
        for ($index = 0; $index -lt $actualTag.Length; $index++) { $difference = $difference -bor ($expectedTag[$index] -bxor $actualTag[$index]) }
        if ($difference -ne 0) {
            throw 'La autenticación del respaldo falló. No se restaurará el contenido.'
        }
        return @{ Header = $header; Keys = $keys; Iv = $iv; CipherLength = $signedLength - $script:HeaderLength }
    }
    finally { $file.Dispose() }
}

function Invoke-MySqlText([string] $OptionsFile, [string[]] $Arguments) {
    $executable = Get-MySqlExecutable 'mysql'
    $process = New-MySqlProcess $executable $Arguments $OptionsFile
    try {
        if (-not $process.Start()) { throw 'No se pudo iniciar mysql.' }
        $stderrTask = $process.StandardError.ReadToEndAsync()
        $stdout = $process.StandardOutput.ReadToEnd()
        $process.WaitForExit()
        $stderr = $stderrTask.GetAwaiter().GetResult()
        if ($process.ExitCode -ne 0) { throw "mysql terminó con código $($process.ExitCode): $stderr" }
        return $stdout.Trim()
    }
    finally { $process.Dispose() }
}

function Invoke-Restore([string] $OptionsFile, [string] $Path, [string] $Target) {
    if ($Target -notmatch '^[A-Za-z0-9_]+$') { throw 'TargetDatabase solo puede contener letras ASCII, dígitos y guion bajo.' }
    $source = Get-RequiredEnvironment 'MYSQL_DATABASE'
    if ([string]::Equals($source, $Target, [System.StringComparison]::OrdinalIgnoreCase)) {
        throw 'El destino de restauración debe ser distinto a la base configurada como origen.'
    }

    $fileData = Assert-Backup $Path
    $existing = Invoke-MySqlText $OptionsFile @('--batch', '--skip-column-names', '--execute', "SELECT SCHEMA_NAME FROM INFORMATION_SCHEMA.SCHEMATA WHERE SCHEMA_NAME = '$Target'")
    if ($existing) { throw "El destino ya existe; no se sobrescribirá: $Target" }

    Invoke-MySqlText $OptionsFile @('--execute', "CREATE DATABASE ``$Target`` CHARACTER SET utf8mb4 COLLATE utf8mb4_0900_ai_ci") | Out-Null
    $created = $true
    $process = $null
    $aes = $null
    $decryptor = $null
    $crypto = $null
    $input = $null
    $boundedInput = $null
    try {
        $executable = Get-MySqlExecutable 'mysql'
        $process = New-MySqlProcess $executable @("--database=$Target") $OptionsFile
        if (-not $process.Start()) { throw 'No se pudo iniciar mysql para importar el respaldo.' }
        $stderrTask = $process.StandardError.ReadToEndAsync()
        $aes = New-Aes $fileData.Keys.Encryption $fileData.Iv
        $decryptor = $aes.CreateDecryptor()
        $input = [System.IO.File]::OpenRead($Path)
        $input.Position = $script:HeaderLength
        $boundedInput = [OJunnySyS.LimitedReadStream]::new($input, [long]$fileData.CipherLength)
        $crypto = [System.Security.Cryptography.CryptoStream]::new($boundedInput, $decryptor, [System.Security.Cryptography.CryptoStreamMode]::Read, $true)
        $buffer = [byte[]]::new($script:ChunkSize)
        while (($read = $crypto.Read($buffer, 0, $buffer.Length)) -gt 0) {
            $process.StandardInput.BaseStream.Write($buffer, 0, $read)
        }
        $process.StandardInput.Close()
        $process.WaitForExit()
        $stderr = $stderrTask.GetAwaiter().GetResult()
        if ($process.ExitCode -ne 0) { throw "La restauración de mysql terminó con código $($process.ExitCode): $stderr" }
        $created = $false
        Write-Output "Restauración verificada en la base nueva: $Target"
    }
    finally {
        if ($crypto) { $crypto.Dispose() }
        if ($decryptor) { $decryptor.Dispose() }
        if ($aes) { $aes.Dispose() }
        if ($input) { $input.Dispose() }
        if ($process) {
            if (-not $process.HasExited) { $process.Kill(); $process.WaitForExit() }
            $process.Dispose()
        }
        if ($created) {
            Invoke-MySqlText $OptionsFile @('--execute', "DROP DATABASE IF EXISTS ``$Target``") | Out-Null
        }
    }
}

$backupFile = [System.IO.Path]::GetFullPath($BackupPath)
$databaseName = Get-RequiredEnvironment 'MYSQL_DATABASE'
if ($databaseName -notmatch '^[A-Za-z0-9_]+$') { throw 'MYSQL_DATABASE solo puede contener letras ASCII, dígitos y guion bajo.' }
$optionsFile = New-MySqlOptionsFile
try {
    if ($Mode -eq 'Backup') {
        if ([System.IO.Path]::GetExtension($backupFile) -ne '.ojdbak') { throw 'Usa la extensión .ojdbak para el archivo cifrado.' }
        Invoke-Backup $optionsFile $databaseName $backupFile
    }
    else {
        if (-not $TargetDatabase) { throw 'Indica -TargetDatabase con el nombre del nuevo esquema de restauración.' }
        Invoke-Restore $optionsFile $backupFile $TargetDatabase
    }
}
finally {
    Remove-Item -LiteralPath $optionsFile -Force -ErrorAction SilentlyContinue
}
