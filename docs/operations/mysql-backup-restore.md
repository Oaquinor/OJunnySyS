# Copias de seguridad y restauración MySQL

El script `scripts/mysql-backup.ps1` produce archivos `.ojdbak` cifrados con AES-256-CBC y autenticados con HMAC-SHA256 (Encrypt-then-MAC). Las llaves de cifrado y autenticación se derivan por respaldo con HKDF-SHA256. `mysqldump` transmite directamente al cifrador: el SQL sin cifrar no se guarda en disco. La restauración valida el HMAC antes de enviar SQL a MySQL.

## Requisitos

- PowerShell 7 o posterior y cliente MySQL 8 (incluye `mysql` y `mysqldump`).
- Variables `MYSQL_HOST`, `MYSQL_PORT`, `MYSQL_DATABASE`, `MYSQL_USER` y `MYSQL_PASSWORD`.
- `OJUNNYSYS_BACKUP_KEY`: clave aleatoria de 32 bytes codificada en Base64. Conservarla fuera de la máquina junto con los respaldos, usando un gestor de secretos. Perderla vuelve irrecuperables los respaldos.

Generar una clave nueva una sola vez y guardarla en el gestor de secretos:

```powershell
[Convert]::ToBase64String([Security.Cryptography.RandomNumberGenerator]::GetBytes(32))
```

No se debe regenerar la llave para cada respaldo ni guardarla junto al archivo `.ojdbak`. Para Laragon se puede pasar la carpeta `bin` del cliente con `-MySqlBinPath`.

## Crear respaldo

```powershell
$env:MYSQL_HOST = '127.0.0.1'
$env:MYSQL_PORT = '3306'
$env:MYSQL_DATABASE = 'OJunnySyS'
$env:MYSQL_USER = 'ojunnysys_backup'
$env:MYSQL_PASSWORD = '...'
$env:OJUNNYSYS_BACKUP_KEY = '...'

pwsh -File scripts/mysql-backup.ps1 `
  -Mode Backup `
  -BackupPath 'D:\Backups\OJunnySyS-2026-11-29.ojdbak' `
  -MySqlBinPath 'C:\laragon\bin\mysql\mysql-8.4.3-winx64\bin'
```

El usuario MySQL debe tener permisos de lectura y privilegios necesarios para rutinas, eventos y triggers que se exporten. La transacción consistente cubre tablas transaccionales InnoDB; otros motores requieren una ventana de mantenimiento.

## Restaurar sin sobrescribir

La restauración requiere un nombre de destino que aún no exista y sea distinto a `MYSQL_DATABASE`. El script crea ese esquema nuevo y lo elimina si el proceso falla; no borra ni sustituye esquemas preexistentes.

```powershell
pwsh -File scripts/mysql-backup.ps1 `
  -Mode Restore `
  -BackupPath 'D:\Backups\OJunnySyS-2026-11-29.ojdbak' `
  -TargetDatabase 'OJunnySyS_RestorePractice' `
  -MySqlBinPath 'C:\laragon\bin\mysql\mysql-8.4.3-winx64\bin'
```

Después de restaurar, validar conteos y datos de negocio en el esquema nuevo antes de promoverlo. Mantener una política de retención de respaldos, cifrar también su almacenamiento y transporte, y programar restauraciones periódicas en una instancia aislada. La creación del archivo por sí sola no prueba recuperación ante desastre.

## Seguridad operativa

- Las credenciales MySQL se entregan mediante un option-file temporal con permisos restringidos y se borran al terminar; no aparecen en argumentos de proceso.
- No guardar la clave en Git, `.env` comprometido, logs, ni junto al respaldo.
- El formato v1 no incluye rotación automática de claves ni compresión. Una rotación requiere migrar/volver a generar respaldos con custodia y verificación de la clave anterior.
- Ejecutar el script con una cuenta de sistema restringida y conceder a la cuenta MySQL solo los permisos requeridos.
