# Validación MySQL de la solución — 2026-11-29

## Alcance

Se levantó MySQL 8.4.3 desde la instalación local de Laragon con un directorio de datos temporal independiente y puerto `33316`. Las pruebas no usaron ni modificaron la base de desarrollo de Laragon. Se aplicaron las migraciones en un esquema vacío, hasta `20261214000000_AuditEventDetails`.

## Resultado en una ejecución limpia

Comando:

```powershell
$env:OJUNNYSYS_TEST_CONNECTION = 'Server=localhost;Port=33316;Database=OJunnySyS_FullRun_20261129;User=root;Password=;'
dotnet test OJunnySyS.slnx --no-restore
```

| Proyecto | Aprobadas | Fallidas | Omitidas |
| --- | ---: | ---: | ---: |
| Domain.Tests | 44 | 0 | 0 |
| Application.Tests | 11 | 0 | 0 |
| Infrastructure.IntegrationTests | 12 | 0 | 0 |
| **Total** | **67** | **0** | **0** |

La suite de infraestructura verificó persistencia y flujos MySQL, incluidos caja, conciliación bancaria, aislamiento de clientes/proveedores, paginación del catálogo, ajustes de inventario, cotizaciones, impuestos POS, recepción/pagos de proveedores, solicitudes de compra, permisos y traducción de consultas SQL.

## Aislamiento de ejecuciones

La primera reejecución manual sobre un esquema ya poblado encontró colisiones en `Tenants.Slug` y `AspNetRoles.RoleNameIndex`, porque algunos fixtures conservan nombres globales fijos. Se corrigió el harness de integración: ahora deriva un esquema `OJunnySyS_IT_<GUID>` en cada ejecución, redirige todos los contextos a ese esquema y lo elimina al cerrar el assembly. El nombre de la base configurada se valida para incluir `Test`, `Tests` o `Integration` antes de crear el esquema temporal.

Después del cambio, se comprobó que una reejecución puede crear/eliminar el esquema sin colisiones y que la suite de infraestructura pasa dos ejecuciones consecutivas con la misma variable `OJUNNYSYS_TEST_CONNECTION` (12/12 en cada una). Se deshabilitó el paralelismo de ese assembly porque cada caso vuelve a invocar migraciones sobre el mismo esquema. La validación final `dotnet test OJunnySyS.slnx --no-restore` pasó con 67/67 pruebas usando MySQL 8.4. El workflow CI conserva una instancia MySQL efímera por job.

El proceso MySQL temporal se apagó después de las verificaciones. El entorno bloqueó la eliminación recursiva de su directorio de datos temporal, que quedó fuera del repositorio y sin un servidor activo.

## Límites

Esta evidencia confirma compilación y pruebas automatizadas. No sustituye la revisión visual de las rutas de la aplicación, las pruebas de interfaz ni una validación de producción/fiscalidad.
