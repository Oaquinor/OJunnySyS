# Trazabilidad: catálogo de proveedores y selección de compras

## Alcance

Esta entrega separa el directorio de proveedores de las órdenes de compra y elimina la selección parcial de los primeros 100 proveedores y productos en el formulario de compra. No declara terminado el módulo de compras ni la auditoría integral del ERP.

| Hallazgo | Causa raíz | Corrección | Validación y estado |
| --- | --- | --- | --- |
| La pantalla de órdenes de compra mezclaba mantenimiento de proveedores y operación de órdenes. | `Purchases.razor` incluía el formulario CRUD de proveedor en la misma pantalla. | Se creó `/app/suppliers`, con búsqueda, paginación, indicadores de activos/inactivos, alta/edición y reactivación/desactivación; la pantalla de compras quedó centrada en órdenes. | La solución compila. La navegación y política `PurchasingWrite` se conectaron en el host. Falta recorrer visualmente la pantalla y validar la persistencia contra una base MySQL desechable. |
| Los combos de compra podían mostrar solo una parte del catálogo. | `SearchSuppliersAsync` y `SearchProductsAsync` limitan resultados; el formulario los cargaba como listas sin búsqueda ni paginación. | Se añadió `PagedSearchLookup<TItem>` y se conectó a consultas paginadas de proveedores y productos activos. La búsqueda tiene debounce, cancela solicitudes anteriores, pagina resultados y registra los errores internos sin exponer detalles al usuario. | Tailwind se regeneró. Compilación de la solución: 0 advertencias, 0 errores. Pruebas unitarias: 36 de dominio y 11 de aplicación aprobadas. |
| Un circuito interactivo necesitaba sincronizar el tenant con el usuario autenticado. | El tenant se establecía en el request HTTP, pero un circuito de Blazor Server mantiene su propio ámbito de ejecución. | Se añadió `TenantContextCircuitHandler` para sincronizar el tenant al abrir y reconectar el circuito; la interfaz muestra un estado claro cuando una cuenta no tiene empresa activa. | Incluido en compilación. Falta una prueba de navegación autenticada multiempresa con MySQL y revisión visual. |

## Resultado de verificación

- `npm run css:build`: correcto.
- `dotnet build OJunnySyS.slnx --no-restore -p:NuGetAudit=false -p:BaseOutputPath=D:\OJunnySyS-build\bin\`: correcto, 0 advertencias y 0 errores. La salida se dirigió a D: porque el servidor local mantenía bloqueadas las DLL de `bin`.
- `dotnet vstest` sobre Domain, Application e IntegrationTests: 36 pruebas de dominio y 11 de aplicación aprobadas; 6 pruebas de integración MySQL omitidas porque no se configuró `OJUNNYSYS_TEST_CONNECTION` a una base de pruebas aislada.
- No se ejecutó una prueba de escritura contra la base usada por la aplicación local. Tampoco se afirma una validación visual de esta pantalla.

## Pendiente en el alcance general

El seguimiento de abajo completa el flujo probado de facturas y CxP basado en facturas, pero no cierra las brechas del mandato integral: notas de crédito de proveedor, adelantos, controles transversales de auditoría y autorización, POS offline, módulos contables/fiscales pendientes y revisión visual del resto del ERP siguen necesitando trabajo y evidencia propios.

## Seguimiento: recepción, factura de proveedor y CxP

| Hallazgo | Causa raíz | Corrección | Validación y estado |
| --- | --- | --- | --- |
| La recepción de mercancía reconocía deuda del proveedor antes de existir una factura. | La recepción contabilizaba directamente en cuentas por pagar y el listado mezclaba órdenes recibidas no facturadas con facturas pagaderas. | Las recepciones ahora contabilizan inventario/impuesto contra mercancía recibida pendiente de factura (2200). El registro de factura reclasifica el importe facturado desde 2200 a CxP (2000). El reporte de facturas por pagar excluye órdenes sin factura y presenta por separado el saldo GRNI; los pagos se aplican únicamente a facturas de proveedor. | La prueba MySQL `PartialReceiptsAndSupplierPayments_PostBalancedEntriesAndUpdateInventoryAndPayables` valida recepción parcial, reclassificación, inventario, pagos y asientos balanceados. Aprobada. |
| Las consultas de antigüedad de CxP y CxC no se traducían correctamente a SQL MySQL. | EF Core intentaba agrupar u ordenar proyecciones de records DTO construidos antes de completar la consulta. | Se hacen agrupación, orden y paginación sobre proyecciones escalares traducibles; los DTO se materializan después de paginar. | Consultas de CxP/GRNI y prueba de cotización aceptada con cartera ejecutadas por la suite de integración MySQL. Aprobadas. |
| La prueba de aislamiento de clientes escribía datos cross-tenant en un mismo contexto sin tenant activo. | El fixture omitía el tenant actual requerido por la protección de escritura del contexto. | Se crean los datos de cada empresa en contextos con su tenant correspondiente. | `CustomerCatalog_PaginatesSearchesAndDoesNotReturnAnotherTenant`, suite MySQL. Aprobada. |
| La prueba de actualización de roles usaba un TenantId aleatorio que no correspondía al Tenant persistido. | El fixture generaba la clave de empresa y luego insertaba otra entidad con una identidad distinta. | La prueba toma el identificador directamente de la instancia de Tenant almacenada antes de crear el usuario. | `EditingCustomRole_UpdatesClaimsAndInvalidatesMemberSessions`, suite MySQL. Aprobada. |
| El gerente integrado no podía aplicar descuentos desde POS. | La consulta exigía un claim personalizado de descuento incluso a roles integrados de administrador/gerente. | Administrador y gerente integrados quedan autorizados por rol; roles personalizados requieren el permiso `DiscountsApply` y estar activos. | `ProductTaxProfile_IsAppliedByPosAndHistoricalSaleKeepsRateSnapshot` comprueba gerente autorizado y cajero rechazado. Aprobada en MySQL. |

## Verificación de seguimiento

- `dotnet build OJunnySyS.slnx --no-restore -p:NuGetAudit=false`: correcto, 0 advertencias y 0 errores.
- Pruebas unitarias: 42 de dominio y 11 de aplicación aprobadas.
- Pruebas de infraestructura contra un esquema MySQL temporal de Laragon: 10 aprobadas, 0 fallidas, 0 omitidas; el esquema se eliminó al terminar.
- `git diff --check`: sin errores de whitespace.
- Esto verifica estos flujos concretos; no certifica el ERP completo ni sustituye la revisión visual, pruebas end-to-end o la validación fiscal/producción descritas en el mandato.

## Organización del repositorio de persistencia

`EfStoreRepository.Purchasing.cs` reunía cinco áreas funcionales en un archivo de aproximadamente 50 KB, incluidas operaciones de cuentas por cobrar y notas de crédito de venta. Se redistribuyeron sus métodos existentes, sin alterar contratos ni reglas, en archivos parciales por responsabilidad: `EfStoreRepository.Suppliers.cs`, `EfStoreRepository.PurchaseOrderCatalog.cs`, `EfStoreRepository.Payables.cs`, `EfStoreRepository.CustomerReceipts.cs`, `EfStoreRepository.PurchaseOrders.cs` y `EfStoreRepository.SupplierPayments.cs`.

La solución vuelve a compilar con 0 advertencias/errores; 42 pruebas de dominio, 11 de aplicación y las 10 pruebas de infraestructura contra MySQL real aprobaron después del movimiento. Esta partición reduce el tamaño y permite ubicar operaciones por módulo, pero `EfStoreRepository` sigue siendo una implementación parcial compartida de `IStoreRepository`; una migración a contratos/repositorios más pequeños requiere cambiar arquitectura y DI de forma gradual, con pruebas por cada contrato.

En el seguimiento se encontró una segunda concentración de responsabilidades en `EfStoreRepository.Catalog.cs` (aproximadamente 39 KB). Se separó en `EfStoreRepository.ProductCatalog.cs`, `EfStoreRepository.Products.cs`, `EfStoreRepository.Customers.cs` y `EfStoreRepository.Inventory.cs`. Se preservaron contratos y comportamiento: build limpio, 42 pruebas de dominio, 11 de aplicación y 10/10 pruebas de infraestructura MySQL aprobadas tras la separación. Las operaciones de historial de venta y estado de cuenta de clientes permanecen junto al parcial de clientes por su relación con el expediente del cliente.

## Seguimiento: devoluciones y notas de crédito a proveedores

| Hallazgo | Corrección | Validación y límite conocido |
| --- | --- | --- |
| No existía un flujo para devolver al proveedor productos ya facturados ni aplicar su nota a CxP. | Se añadió `/app/purchase-credit-notes`, la API `/api/v1/supplier-credit-notes`, un caso de uso dedicado, entidades y persistencia multiempresa, listado paginado, consulta de cantidades retornables y numeración única por proveedor. El registro bloquea factura, orden, producto y existencia; impide devolver cantidades duplicadas o stock que ya no esté en el almacén; deja movimiento de salida, reversiones de inventario/impuesto y asiento de diferencia de costo. | La prueba `PartialReceiptsAndSupplierPayments_PostBalancedEntriesAndUpdateInventoryAndPayables` valida idempotencia, cambio de payload rechazado, disminución de stock, impuesto revertido, asiento balanceado y saldo CxP en cero. Suite de integración MySQL: 10/10 aprobadas. |
| El scaffolding de migración generó DDL ajeno a la nota y no compatible con el historial aplicado. | La migración quedó reducida a las dos tablas nuevas, índices necesarios y clave única compuesta de línea de factura requerida por la FK multiempresa; los nombres de índice respetan el límite de MySQL. | La suite migra desde cero sobre un esquema desechable de Laragon y ejecuta todos los flujos de integración. |
| El excedente de una nota sobre la factura original necesitaba quedar como crédito reutilizable. | Las notas registran por separado el importe aplicado a la factura original y el saldo a favor. El excedente se reconoce en la cuenta 1210 y se puede aplicar desde la misma pantalla a facturas abiertas del mismo proveedor. Cada aplicación valida saldo, bloquea nota y factura, es idempotente y genera asiento CxP contra créditos a favor. | La prueba MySQL `PartialReceiptsAndSupplierPayments_PostBalancedEntriesAndUpdateInventoryAndPayables` valida un crédito excedente, su aplicación a otra factura, reintento idempotente, saldo CxP y ambos asientos balanceados. |

La prueba de la devolución incluye una línea gravada al 18% y costo de libro distinto al precio facturado; verifica impuesto revertido, exceso a favor, aplicación posterior, reintento idempotente y contabilidad cuadrada. La nota, la aplicación y los anticipos independientes tienen rutas API y pantallas operativas con historial reciente. Los anticipos a proveedores ya admiten salidas bancarias o de caja (con turno abierto), saldo disponible, aplicación idempotente a facturas del mismo proveedor y asientos contables balanceados usando la cuenta 1210; su migración es `20261212000000_SupplierAdvances`. La prueba MySQL integrada valida registro, replay, aplicación, saldo pendiente y asientos del anticipo.
