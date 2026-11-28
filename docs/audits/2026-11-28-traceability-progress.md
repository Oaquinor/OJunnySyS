# Trazabilidad de reestructuración — 28/11/2026

Este registro documenta el bloque verificado de proveedores y contexto multiempresa. No certifica que OJunnySyS esté completo ni listo para producción; el mandato integral continúa abierto.

| Hallazgo | Causa | Corrección | Evidencia disponible | Estado / límite |
|---|---|---|---|---|
| La pantalla de compras mezclaba el directorio con la creación de órdenes. | Proveedores y abastecimiento compartían ruta y formularios. | Se separó el directorio `/app/suppliers`; `/app/purchases` conserva órdenes, recepciones y pagos y enlaza a proveedores. | Build de la solución; instancia nueva en `localhost:5161`; navegación autenticada por ambas rutas y consulta MySQL. | Integrado; el tenant local no tiene proveedores y no se hizo CRUD destructivo para probar el formulario. |
| El mantenimiento no ofrecía listado escalable ni métricas independientes. | Consulta limitada a búsqueda de 100 filas y ausencia de contrato de catálogo paginado. | Se añadieron consulta/paginación de servidor, filtro de activos, métricas por estado y endpoints de catálogo. | Build; contrato y consulta tenant-scoped; 2 pruebas de dominio del ciclo de estado. | Implementado; las pruebas no ejercitan aún consultas EF/MySQL de este catálogo. |
| El selector de proveedor en órdenes dejaba fuera a empresas con más de 100 proveedores. | La pantalla usaba la búsqueda corta con límite de 100 sin búsqueda/paginación en la selección. | La orden permite buscar con debounce y recorrer páginas de 25 proveedores activos; la selección se reinicia cuando cambia el conjunto filtrado y las solicitudes anteriores se cancelan. | Build de la solución; Edge mostró selector, búsqueda y estado vacío cargados desde MySQL, sin error. | Implementado; el tenant local tiene cero proveedores, así que no se verificó navegación entre páginas con datos reales. |
| La activación de proveedores no existía y el cambio podía ignorar ediciones concurrentes. | Solo se exponía desactivación lógica. | Se agregó activación idempotente y cambio de estado con `ExpectedRevision`; se conserva el historial de compras. | 2 pruebas de dominio; manejo HTTP de conflicto `409`. | Implementado; falta prueba de integración MySQL para concurrencia. |
| El buscador compartido consultaba en cada tecla y podía emitir resultados obsoletos. | El control común no aplicaba debounce; la pantalla no cancelaba solicitudes anteriores. | Se añadió debounce cancelable al componente y cancelación de carga al salir/cambiar filtros en proveedores. | Build de la solución y revisión de cancelación en consulta de página y métricas. | Implementado en el control compartido; la búsqueda de proveedores se validará en navegador con el servidor actualizado. |
| Una cuenta de plataforma sin `tenant_id` podía navegar internamente a `/app` y terminar con error al cargar datos. | El middleware cubría solicitudes HTTP completas, pero la navegación de Blazor y el alcance de servicios del circuito no garantizaban el contexto. | Se sincroniza `TenantContext` al abrir/reconectar el circuito y el layout presenta un estado de administración/soporte si falta empresa. | Inspección visual del error en la versión previa; build de la solución; en `localhost:5161` se inició sesión y se abrieron proveedores y compras sin error. | El usuario local pudo operar con tenant activo; aún falta verificar la rama concreta de principal sin `tenant_id` y la navegación a administración de empresas. |

## Validación ejecutada

- `dotnet build OJunnySyS.slnx --no-restore`: el compilador informó 0 advertencias y 0 errores. En Windows el proceso devolvió código 1 después de terminar por una excepción `ObjectDisposedException` del logger de instalación del SDK; no ocurrió durante la compilación.
- `dotnet test tests/OJunnySyS.Domain.Tests/OJunnySyS.Domain.Tests.csproj --no-build`: 36 aprobadas.
- `dotnet test tests/OJunnySyS.Application.Tests/OJunnySyS.Application.Tests.csproj --no-build`: 11 aprobadas.
- Las 6 pruebas de `Infrastructure.IntegrationTests` aparecen omitidas porque requieren `OJUNNYSYS_TEST_CONNECTION`. No se ejecutaron contra la base de desarrollo del usuario.
- La instancia que sigue abierta en `localhost:5160` fue compilada antes del cambio de protección de circuito/layout. Su ruta de proveedores muestra el error tenant esperado de esa versión; no se atribuye esa observación a la nueva compilación.

## Pendiente relacionado

1. Ejecutar pruebas de integración contra una base MySQL descartable y validar aislamiento tenant, filtros, paginación y concurrencia de proveedores.
2. Validar con un principal sin `tenant_id` la guardia de navegación y la salida al panel de administración; crear una base/fixture descartable para probar CRUD, conflictos y más de 25 proveedores.
3. Continuar la auditoría por módulos del mandato maestro: permisos, ciclo documental, facturas/solicitudes de compra, cuentas por pagar independientes, integridad contable, búsqueda en listados, biblioteca visual, reportes, PWA, accesibilidad y recorridos responsivos.
