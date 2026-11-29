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

## Condición de repetición

Las pruebas de infraestructura crean registros con slugs y nombres globales fijos. Por ello cada ejecución completa requiere un esquema vacío. Repetirlas sobre el esquema que ya utilizó una ejecución aprobada produjo conflictos por claves únicas (`Tenants.Slug` y `AspNetRoles.RoleNameIndex`); no es una regresión de la ejecución limpia. El workflow CI proporciona una instancia MySQL efímera por job, por lo que conserva esta condición de aislamiento.

El proceso MySQL temporal se apagó después de las pruebas. La eliminación automática del directorio de datos temporal fue rechazada por la política del entorno; quedó fuera del repositorio y no tiene un servidor activo.

## Límites

Esta evidencia confirma compilación y pruebas automatizadas. No sustituye la revisión visual de las rutas de la aplicación, las pruebas de interfaz ni una validación de producción/fiscalidad.
