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

## Validación local de certificado e-CF

`ElectronicFiscalLocalCertificateValidationTests` incluye una prueba con certificado efímero generado y otra opcional para un PKCS#12 local del operador. Esta última lee `OJUNNYSYS_LOCAL_CERTIFICATE_PATH` y `OJUNNYSYS_LOCAL_CERTIFICATE_PASSWORD` del entorno del proceso, valida XSD y firma sobre un e-CF32 sintético y falla si se intenta usar red, persistencia o el protector de secretos. El arreglo de bytes del certificado se borra al terminar. No utiliza MySQL ni necesita una cuenta DGII.

Ejecuta solo esa prueba con:

```powershell
dotnet test tests/OJunnySyS.Infrastructure.IntegrationTests/OJunnySyS.Infrastructure.IntegrationTests.csproj -c Release --filter FullyQualifiedName~Optionally_validates_an_operator_supplied_pfx_without_network_or_persistence
```

Define las dos variables únicamente en el proceso local que ejecuta la prueba; no guardes la contraseña en archivos del repositorio ni en los argumentos de `dotnet test`. Si faltan, la prueba se omite como inconclusa.

## Pruebas de interfaz con Playwright

Las pruebas de `tests/e2e` primero reinician exclusivamente una base local con uno de estos nombres exactos: `OJunnySyS_E2ETests` o `OJunnySyS_IntegrationTests`. El servidor temporal se inicia después del reinicio en `127.0.0.1:5162`, aplica migraciones y crea el administrador `e2e-admin@ojunny.test`. La conexión predeterminada es `OJunnySyS_E2ETests` en MySQL local (`127.0.0.1:3307`). Si el puerto o usuario no coincide con Laragon, define `OJUNNYSYS_E2E_CONNECTION` con una de esas bases dedicadas y permisos `CREATE DATABASE`/`DROP DATABASE`. El mecanismo rechaza hosts remotos y cualquier otro nombre de base para impedir borrar accidentalmente datos de desarrollo o producción.

Requisitos: Node.js 22 o superior, .NET 10, MySQL accesible y permisos de migración sobre la base de pruebas.

```powershell
npm ci
npx playwright install chromium
npm run test:e2e
```

La suite comprueba la presentación pública y los metadatos SEO principales, el inicio de sesión, la navegación POS/Productos en móvil y escritorio, y el flujo de cobro en efectivo: apertura de turno, venta con impuesto, recibo, conteo y cierre cuadrado de caja. En CI se ejecuta después de las pruebas .NET y utiliza la instancia MySQL efímera del workflow. Playwright guarda trazas, capturas de fallos e informe HTML para diagnóstico.

Para usar un servidor de pruebas iniciado manualmente, configura `OJUNNYSYS_E2E_BASE_URL` y `OJUNNYSYS_E2E_REUSE_SERVER=1`. En este modo Playwright no inicia otro servidor ni reinicia la base; el responsable de la ejecución debe preparar su base aislada y esperar HTTP 200 en `/health/ready` antes de lanzar los casos. Si el servidor no responde, la prueba falla sin intentar sustituirlo.
