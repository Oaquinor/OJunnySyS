# Pruebas

## Suite MySQL de integración

Las pruebas de `OJunnySyS.Infrastructure.IntegrationTests` requieren MySQL 8.4 y la variable `OJUNNYSYS_TEST_CONNECTION` con acceso al servidor MySQL. La base indicada en esa cadena debe ser exclusiva para pruebas y su nombre debe incluir un segmento `Test`, `Tests` o `Integration`, por ejemplo `OJunnySyS_IntegrationTests`.

El harness no usa directamente el esquema configurado. Al iniciar, crea `OJunnySyS_IT_<GUID>`, redirige las pruebas a ese esquema y lo elimina en `AssemblyCleanup`. La cuenta necesita permisos `CREATE DATABASE` y `DROP DATABASE`, además de los permisos de esquema usados por las migraciones. Un esquema único por ejecución hace que se puedan repetir las pruebas sin colisiones de tenants y roles sembrados.

Las pruebas de infraestructura se ejecutan en serie. Cada caso vuelve a invocar las migraciones sobre el mismo esquema del assembly; ejecutarlas en paralelo puede competir al crear tablas e índices.

Ejemplo en PowerShell:

```powershell
$env:OJUNNYSYS_TEST_CONNECTION = 'Server=127.0.0.1;Port=3306;Database=OJunnySyS_IntegrationTests;User ID=root;Password=<contraseña>;'
dotnet test tests/OJunnySyS.Infrastructure.IntegrationTests/OJunnySyS.Infrastructure.IntegrationTests.csproj
```

Para compilar y ejecutar todos los proyectos de prueba:

```powershell
dotnet test OJunnySyS.slnx
```

Si no se define la variable, las pruebas que requieren persistencia MySQL se reportan como inconclusas. No configures aquí la conexión de desarrollo o producción: el nombre debe identificar una base de pruebas y la suite creará y eliminará un esquema generado.
