# Facturación administrativa

## Flujo implementado

La pantalla `/app/sales/invoices/new` pertenece al módulo Ventas y caja y requiere `sales-invoices.manage`, un permiso independiente de `pos.use`. Los roles Administrador y Gerente lo reciben; los roles personalizados deben seleccionarlo explícitamente. El formulario consulta clientes y artículos con paginación y permite elegir punto de facturación, vencimiento, vendedor, lista de precios y NCF B01/B02 con secuencia disponible.

El punto comparte la numeración, el almacén y el centro de costo configurados en terminales. La emisión administrativa es a crédito y no requiere un turno abierto. Se puede registrar un cobro inicial junto con la emisión, o cobrar posteriormente desde cuentas por cobrar mediante sus medios y controles existentes.

1. **Revisar factura** consulta en servidor el stock del almacén, los precios de la lista seleccionada y los impuestos actuales. No mueve inventario, numeración ni contabilidad.
2. **Emitir factura** vuelve a calcular y compara la huella del detalle revisado. Si cambian precio, impuesto, cantidad o identidad del artículo, exige una nueva revisión. La transacción revierte inventario y numeración ante un rechazo.
3. La emisión utiliza el mismo motor transaccional que POS: numeración, secuencia NCF cuando corresponde, costo histórico, stock del almacén, movimientos, cuenta por cobrar y asiento de doble partida. `Sale.Origin` distingue las facturas administrativas de ventas POS y conserva las ventas históricas como POS mediante una migración aditiva.
4. El navegador conserva el comando exacto antes de enviarlo, separado por empresa y usuario. Web Locks evita sobrescribir una emisión pendiente desde otra pestaña. Una recarga o interrupción permite reintentar la misma clave; no se libera un resultado incierto para emitir otro documento.
5. La impresión `/app/sales/invoices/{id}/print` ofrece A4 y plantillas activas de **Factura de venta** del diseñador, con las mismas reglas de papel/márgenes que compras. Conserva encabezado, detalle y totales; registra la lectura auditada. El permiso de facturación permite imprimir facturas administrativas, mientras `sales.read` permite consultar documentos de ventas en general. La vista de comprobantes/devoluciones mantiene sus permisos existentes.

## API y arquitectura

- `POST /api/v1/sales/invoices/preview` recibe `PrepareSalesInvoiceRequest` y devuelve el desglose y `PricingVersion`.
- `POST /api/v1/sales/invoices/` recibe `IssueSalesInvoiceRequest` con clave idempotente y versión revisada. Un cambio de precios devuelve HTTP 409.
- `SalesInvoiceService` y `ISalesInvoiceRepository` separan el caso de uso; `EfSalesRepository` coordina el motor común. El cálculo compartido de líneas también conserva los precios históricos al convertir cotizaciones aceptadas.
- La impresión utiliza `SalesInvoiceLines`, `ReportTemplateLayout` y `ReportPaperSettings`. No agrega CSS por pantalla ni lógica de negocio a JavaScript.

## Límites vigentes

Este flujo emite documentos actuales a crédito con artículos existentes y precios del catálogo/lista. Incluye borradores administrativos guardados en MySQL. No incluye edición posterior del documento emitido ni fecha de emisión retroactiva. El almacenamiento de recuperación corresponde a una emisión pendiente, no sustituye un módulo de borradores. La firma/envío de e-CF continúa en el flujo fiscal existente y requiere la configuración y autorizaciones correspondientes; esta implementación no prueba certificación ni envío real ante DGII.

## Evidencia

Las pruebas MySQL verifican revisión sin efectos, reversión por cambio de precios sin consumir NCF/numeración, emisión sin caja, un solo movimiento y asiento, reintento después de cambiar el catálogo, saldo/cobro posterior y aislamiento del cliente. Se verifica también la conversión histórica de cotizaciones tras extraer el cálculo común. Las pruebas de permisos separan facturación de POS; el recorrido Chromium cubre revisión móvil, emisión, recuperación de una respuesta perdida, stock y PDF A4.

## Borradores: guardado, recuperación y emisión

Se agregó `SalesInvoiceDraft` con título, autor, contenido, estado y revisión optimista; el filtro de empresa y la auditoría se aplican también a esta entidad. La migración `SalesInvoiceDrafts` crea su tabla sin alterar ventas existentes. La API permite crear, consultar, paginar y actualizar borradores mediante `/api/v1/sales/invoices/drafts`, con el permiso de facturación comprobado nuevamente en el repositorio. Guardar no calcula cobros ni consume existencias, NCF o numeración.

La pantalla permite nombrar, guardar, abrir y editar borradores con paginación. Antes de emitir hay que guardar los cambios y revisar los importes vigentes. La emisión bloquea la fila del borrador, comprueba contenido y revisión y guarda el vínculo a la factura en la misma transacción que inventario, numeración, cartera y asiento. El reintento con la misma clave recupera la factura; otra clave no puede emitir otra venta para el mismo borrador. Al emitir, el borrador deja de aparecer entre los pendientes.

## Cancelación e historial de borradores

El listado permite consultar pendientes, emitidos y cancelados con paginación por estado. Los emitidos enlazan a su factura. Los pendientes pueden cancelarse después de una confirmación explícita; **Volver** cierra la confirmación sin cambiar datos. La cancelación conserva el registro y su auditoría, comprueba la revisión y el permiso actual de facturación y bloquea posteriores cambios o emisión. No modifica existencias, cuentas por cobrar, asientos, numeración ni NCF.

`POST /api/v1/sales/invoices/drafts/{id}/cancel` recibe `ExpectedRevision`. Una revisión desactualizada devuelve HTTP 409. `GET /api/v1/sales/invoices/drafts?status=Cancelled` consulta el historial cancelado; los estados admitidos son `Draft`, `Issued` y `Cancelled`. El estado predeterminado sigue siendo `Draft`.

## Cobro inicial atómico

En la revisión se puede activar **Registrar cobro inicial**, elegir un medio activo, un importe parcial o total y una referencia. Esta operación requiere además `receivables.manage`; el servidor consulta el rol activo aunque la pantalla ya estuviera abierta. El cobro usa el mismo punto de facturación. El efectivo requiere un turno abierto.

`IssueSalesInvoiceRequest.InitialReceipt` usa el contrato de cobros de clientes con su propia clave idempotente. Factura, inventario, numeración/NCF, borrador, recibo y ambos asientos se guardan dentro de una sola transacción. Un cobro rechazado revierte todo. La migración aditiva conserva la clave del recibo inicial en la venta para que un reintento no pueda quitarlo, sustituirlo ni cambiar su importe. La recuperación del navegador conserva también el medio, importe y referencia.

`CustomerReceiptRecorder` concentra la contabilización reutilizada por emisión y cuentas por cobrar. `PaymentDestinationResolver` comparte entre POS y cobros la selección del banco del punto; si no hay asignación específica, valida la cuenta general del medio. Una asignación bancaria inválida no se sustituye silenciosamente. Los abonos registrados se muestran en la impresión de la factura.

Verificación MySQL: permiso separado, rechazo por sobrepago y efectivo sin turno sin consumir documentos ni stock, banco del punto distinto al general, emisión y abonos posteriores sin duplicados, y conversión de cotización conservada. El recorrido de navegador comprueba cobro parcial, recuperación de una respuesta perdida, rechazo de cambios al cobro original e impresión de los abonos.

## Artículos de importe cero con costo

La contabilización distingue el importe comercial del costo de inventario. Si una factura tiene total cero pero sus artículos tienen costo conocido, registra únicamente el débito al costo de ventas y el crédito al inventario. No crea líneas de cartera o ingresos por cero ni incrementa el valor acumulado de compras del cliente. El reintento conserva una sola salida y un solo asiento.

## Fecha comercial de contabilización

El asiento de venta convierte el instante de creación mediante `IBusinessClock.ToBusinessTime`, el mismo criterio usado por los cobros. El control de períodos cerrados recibe esta fecha comercial; una emisión rechazada revierte inventario, numeración y factura. Los instantes originales continúan almacenándose en UTC.

## Descuentos por artículo

La factura admite descuentos porcentuales entre 0 y 100 con el permiso `sales.discounts.apply`, compartiendo la autorización del POS. El servidor verifica el permiso al revisar y al emitir; un mismo producto no admite porcentajes distintos en una factura. Los borradores conservan el porcentaje, la revisión incluye su importe y calcula el impuesto sobre el neto. La huella de revisión incorpora el descuento y la impresión lo identifica por artículo.

## Cobro inicial dividido

`IssueSalesInvoiceRequest.InitialReceipts` permite entre uno y diez recibos con medios y claves únicos e importes positivos de hasta dos decimales. Es alternativo a `InitialReceipt`, que sigue admitiendo los comandos anteriores. Cada recibo usa el punto de facturación y el destino contable del medio; el efectivo necesita un turno abierto. El total cobrado puede ser parcial o igual al total de la factura.

Todos los recibos se registran dentro de la transacción de emisión. El fallo de cualquier medio revierte factura, recibos, numeración, inventario y asientos. El marcador existente de cobro inicial guarda, para conjuntos, una huella determinista de claves, importes, medios, referencias y punto. Así el reintento acepta cambiar el orden del conjunto, pero rechaza agregar, quitar o modificar cobros. Para comandos individuales conserva la clave histórica. La recuperación del navegador restaura todos los medios y la impresión muestra cada recibo por separado.

`SalesInvoiceCollectionRules` centraliza las validaciones de estructura, claves, medios, importes y punto para el servicio, el repositorio y la pantalla. Antes de conservar un comando pendiente, la pantalla comprueba también el total contra la revisión. Los errores de entrada conservan la revisión y permiten corregir el cobro; un rechazo del servidor después del envío libera el comando y exige revisar de nuevo. Los resultados inciertos siguen conservando el comando exacto.


## Precio manual administrativo

El permiso `sales.prices.override` es independiente de descuentos y POS. El usuario autorizado puede elegir explícitamente precio manual por artículo, indicar importe de cero o mayor con dos decimales y motivo obligatorio (hasta 300 caracteres) en la moneda de la empresa. Se puede restaurar el precio de catálogo antes de emitir. El servidor vuelve a comprobar permiso al guardar borrador, revisar y emitir una nueva factura. No se modifican precios de producto o lista.

La línea conserva precio aplicado, referencia de catálogo/lista y motivo y moneda internos; la huella revisada incluye estos valores y detecta cambios del catálogo incluso si el precio manual no cambia. El reintento exacto de una emisión registrada recupera el documento previo, sin afectar stock, numeración ni contabilidad otra vez. El motivo no se muestra en la impresión al cliente, donde aparece la referencia y precio aplicado. Borradores anteriores sin precio manual siguen vigentes; migración aditiva sin backfill de valores inventados. La validación fiscal y emisión e-CF real quedan fuera de este cambio.
