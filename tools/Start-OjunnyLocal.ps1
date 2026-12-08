param([switch]$NoLaunchProfile, [switch]$Published, [switch]$PrepareOnly, [string]$PublishedPath,
    [ValidateSet('Debug','Release','Review')][string]$Configuration = 'Debug', [ValidateRange(1,65535)][int]$Port = 5144)

$ErrorActionPreference = 'Stop'
if ($PrepareOnly -and -not $Published) { throw 'PrepareOnly requiere Published.' }
if ($PublishedPath -and ($Published -or $PrepareOnly)) { throw 'Usa PublishedPath para iniciar una publicación existente, o Published para generar una nueva.' }
$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$environmentFile = Join-Path $repoRoot '.env'
if (-not (Test-Path -LiteralPath $environmentFile)) {
    throw 'Falta .env. Copia .env.example a .env y define la contraseña del administrador local antes de iniciar.'
}

$settings = @{}
foreach ($line in Get-Content -LiteralPath $environmentFile) {
    if ($line -match '^\s*([A-Za-z_][A-Za-z0-9_]*)\s*=\s*(.*?)\s*$' -and -not $line.TrimStart().StartsWith('#')) {
        $settings[$Matches[1]] = $Matches[2]
    }
}
foreach ($required in 'MYSQL_DATABASE','MYSQL_USER','MYSQL_PASSWORD','BOOTSTRAP_ADMIN_EMAIL','BOOTSTRAP_ADMIN_PASSWORD') {
    if ([string]::IsNullOrWhiteSpace($settings[$required])) { throw "Define $required en .env." }
}

$mysqlPort = if ($settings['MYSQL_PORT']) { $settings['MYSQL_PORT'] } else { '3306' }
$env:ConnectionStrings__OjunnySyS = "Server=127.0.0.1;Port=$mysqlPort;Database=$($settings['MYSQL_DATABASE']);User ID=$($settings['MYSQL_USER']);Password=$($settings['MYSQL_PASSWORD']);"
$env:BootstrapAdmin__Email = $settings['BOOTSTRAP_ADMIN_EMAIL']
$env:BootstrapAdmin__Password = $settings['BOOTSTRAP_ADMIN_PASSWORD']
$env:BootstrapAdmin__DisplayName = if ($settings['BOOTSTRAP_ADMIN_DISPLAY_NAME']) { $settings['BOOTSTRAP_ADMIN_DISPLAY_NAME'] } else { 'Administrador' }
$env:ASPNETCORE_ENVIRONMENT = 'Development'
$env:ASPNETCORE_URLS = "http://localhost:$Port"
if ([string]::IsNullOrWhiteSpace($env:DataProtection__ApplicationName)) {
    $env:DataProtection__ApplicationName = if ($settings['DATA_PROTECTION_APPLICATION_NAME']) { $settings['DATA_PROTECTION_APPLICATION_NAME'] } else { Join-Path $repoRoot 'src/OJunnySyS.Web' }
}

Push-Location $repoRoot
try {
    if ($PublishedPath) {
        $existingPublication = (Resolve-Path -LiteralPath $PublishedPath).Path
        $assemblyPath = Join-Path $existingPublication 'OJunnySyS.Web.dll'
        if (-not (Test-Path -LiteralPath $assemblyPath -PathType Leaf)) { throw 'La carpeta no contiene una publicación de OJunnySyS.' }
        dotnet $assemblyPath --contentRoot $existingPublication --urls "http://localhost:$Port"
    }
    elseif ($Published) {
        npm run css:build
        if ($LASTEXITCODE -ne 0) { throw 'No se pudo generar Tailwind.' }
        $publishDirectory = Join-Path $repoRoot ('artifacts/local-preview/' + [DateTime]::UtcNow.ToString('yyyyMMddHHmmssfff'))
        $buildDirectory = Join-Path $publishDirectory 'build'
        dotnet publish src/OJunnySyS.Web/OJunnySyS.Web.csproj --configuration Release --artifacts-path $buildDirectory --output $publishDirectory -p:UseAppHost=false
        if ($LASTEXITCODE -ne 0) { throw 'No se pudo publicar la aplicación local.' }
        if ($PrepareOnly) {
            Write-Host 'Publicación preparada. Iníciala con PublishedPath cuando termines de verificarla:'
            Write-Output $publishDirectory
            return
        }
        Write-Host "OJunnySyS publicado localmente en http://localhost:$Port"
        dotnet (Join-Path $publishDirectory 'OJunnySyS.Web.dll') --contentRoot $publishDirectory --urls "http://localhost:$Port"
    }
    elseif ($NoLaunchProfile) { dotnet run --project src/OJunnySyS.Web --configuration $Configuration --no-launch-profile --urls "http://localhost:$Port" }
    else { dotnet run --project src/OJunnySyS.Web --configuration $Configuration --launch-profile http --urls "http://localhost:$Port" }
    if ($LASTEXITCODE -ne 0) { throw "La aplicación terminó con código $LASTEXITCODE." }
}
finally { Pop-Location }
