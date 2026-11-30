# Auditoría funcional de Alegra

## Alcance y método

La revisión se hizo en la cuenta de prueba abierta por el propietario, leyendo pantallas, formularios, columnas, selectores y estados vacíos. No se copiaron datos privados de la cuenta. Se creó únicamente el artículo `TEST OJunnySyS - Producto demo POS` para verificar que el catálogo de Contabilidad se sincroniza con POS. Se preparó un carrito de RD$100 para leer el paso de cobro y se descartó antes de confirmar el pago. No se crearon facturas, pagos, movimientos de caja ni cierres.

La prueba está en República Dominicana y muestra numeración fiscal NCF, DOP, sucursal, almacén y cuentas. Los formularios fiscales y la facturación electrónica oficial necesitan reglas locales y validación DGII antes de ofrecerse como funcionalidad fiscal.

## Alegra Contabilidad: módulos observados

| Área | Funciones visibles observadas | Estado de OJunnySyS |
|---|---|---|
| Inicio | Tarjetas de cuentas por cobrar/pagar, impuestos, productos vendidos, devoluciones, clientes con ventas y ventas por período; selectores de período | Panel diario y ventas básicos; falta panel configurable y métricas fiscales/retornos |
| Ingresos | Facturas normales y rápidas, recurrentes, cobros, notas de crédito/débito, cotizaciones, conduces; cliente, NCF, vendedor, almacén, centro de costo, lista de precios, moneda, vencimiento, descuentos, impuestos, retenciones, notas, términos, pagos y formato de impresión | POS/ventas con cliente, vendedor, pagos, stock e impuestos por producto; descuentos por línea autorizados por rol, guardados como snapshot y reflejados en impuestos/recibos/devoluciones; cotizaciones con precios/impuestos históricos, vigencia, estados y vista imprimible con identidad comercial, partidas y desglose de impuestos; una aceptada se convierte idempotentemente en venta a crédito conservando el importe ofertado y registrando inventario/cartera; devoluciones parciales con nota de crédito, restock en almacén original, abono de cartera o reembolso contabilizado; faltan envío por correo, conduces/facturas independientes, NCF/DGII, multimoneda, retenciones, términos y revisión fiscal |
| Compras | Facturas de proveedor, pagos/gastos, gastos menores y recurrentes, notas, órdenes, recepción de comprobantes | Proveedores, órdenes con impuesto desglosado por línea, recepción parcial/completa idempotente, saldos, pagos idempotentes y su registro contable; faltan la factura de proveedor como documento legal, gastos libres/recurrentes y gestión de comprobantes |
| Contactos | Clientes y proveedores centralizados con historial de documentos | CRM de clientes con datos fiscales y de facturación, contactos múltiples por cliente con cargo/correo/teléfono, contacto principal, archivado, etiquetas e historial unificado de cotizaciones, ventas, pagos/recibos, notas de crédito, oportunidades y actividades. Pendiente: documentos fiscales/regulatorios y expediente de proveedor separado |
| Inventario | Productos/servicios, valoración por fecha/almacén, ajustes, importación/actualización masiva, listas de precios, almacenes/transferencias, categorías, variantes y atributos/campos personalizados | Catálogo, costo promedio ponderado, unidades sin costo conocidas, stock por almacén y movimientos; ajustes auditables con sobrante/merma, conciliación a conteo físico, motivo, operador, costo histórico, idempotencia y asiento de contrapartida; transferencias entre almacenes; importación CSV UTF-8 con vista previa, límites, detección de SKU/código de barras repetido, altas/actualizaciones tenant-scoped y transacción atómica que conserva existencias/costos. Las listas por empresa ya admiten precios de artículo, activación controlada y uso desde ambos POS; siguen pendientes variantes y atributos/campos personalizados |
| Bancos y cajas | Cuentas de efectivo/banco/tarjeta, movimientos, transferencias y conciliación bancaria con balance inicial, cargos/entradas y diferencia | Caja operativa por terminal y turnos; ahora incluye cuentas bancarias enlazadas a cuenta contable, importación de extractos CSV con mapeo de columnas, coincidencia exacta por signo e importe, partidas pendientes, saldo conciliado, prevención de períodos superpuestos y cierre auditable. Falta automatizar conciliación de pagos de tarjeta/transferencias y soportar formatos bancarios locales variados. |
| Contabilidad | Catálogo de cuentas, asientos, activos, libro diario y complementos contables | Catálogo por empresa, cuentas base protegidas, asientos manuales de doble partida, libro diario y balance de comprobación; ventas, recepciones de compra, pagos a proveedores, entradas/retiros manuales de caja y diferencias de arqueo generan asientos balanceados. Pendiente: cierres de período, activos e informes fiscales. |
| Reportes | 7 reportes de ventas, 7 administrativos, 1 financiero, 9 contables, 8 fiscales, 2 para exportar, favoritos e historial de exportación. En Ventas generales se observaron rango de fecha, almacén, numeración y más filtros; tarjetas de ventas brutas, notas de crédito, antes/después de impuestos y total; gráfico Total ventas y descarga. | Ventas por día, método, producto y vendedor; ventas netas de devoluciones; filtros por almacén, vendedor y número de venta/nota; detalle cronológico con cliente, vendedor, medio, subtotal, impuesto, total, cobro y saldo actual; CSV con agregados y documentos. Arqueos, antigüedad y estado de cuenta por cliente con saldo inicial/corrido y exportación. Pendientes: reportes administrativos/contables/fiscales adicionales, favoritos e historial de exportaciones. |
| Tareas | Bandeja de tareas y notificaciones | CRM tiene actividades y vencimientos; ampliar bandeja, asignación, alertas y filtros |
| Configuración | Empresa/usuarios/perfil, centros de costo, monedas; términos, NCF y vendedores; plantillas; impuestos/retenciones/categorías; configuración contable, cierre, tipos/numeraciones; notificaciones/correos; campos personalizados/variantes; integraciones e historial | Empresa/impuesto general y catálogo de perfiles de tasa por empresa reutilizable en productos, con tasa histórica por línea; impresión base, identidad y usuarios/plataforma. Faltan validación fiscal DGII/NCF, retenciones, numeraciones, centros de costo, usuarios por sucursal, auditoría y preferencias documentales |

## POS: recorrido y hallazgos

### Reportes de ventas observados en Alegra

La categoría Ventas presenta estos siete reportes: Ventas generales, Ventas por producto/servicio, Ventas por cliente, Rentabilidad por producto, Ventas por vendedor, Estado de cuenta por cliente y Ventas por almacén. La vista general incluye período, almacén, numeración y filtros adicionales, además de totales antes/después de impuestos, notas de crédito, gráfico de ventas y descarga. En la inspección individual adicional se confirmaron: producto/servicio con cantidades y ventas antes/después de impuestos (incluye documentos pendientes de pago); cliente con período y descarga; rentabilidad con vendido, costo y total/porcentaje y botón Personalizar; vendedor con período, vendedor y almacén; estado de cuenta con selección obligatoria de cliente, fecha de corte y vencimiento, y envío del informe al cliente; almacén con filtros, ranking de cinco almacenes por ingresos y ventas, y detalle de subtotal, devoluciones e impuestos. La cuenta tiene pocos movimientos, por lo que la mayoría de vistas estaban vacías y no fue posible verificar todas las columnas de los seis informes.

### Pantalla principal y terminal

- El POS es una aplicación separada de Contabilidad y abre desde el selector de soluciones. La cabecera muestra disponibilidad, sucursal/terminal activa, sesión de caja, búsqueda por nombre/código de barras y selector de productos.
- La venta incluye lista de precios, numeración NCF, cliente (Consumidor final predeterminado), atajo de cliente nuevo, vista previa de impresión, preferencias de venta, carrito y botón de cobro.
- Un producto creado en el catálogo contable se sincronizó y apareció en POS con existencias y precio. Una búsqueda lenta mostró el estado de carga y después cargó el artículo.
- El carrito calcula el total y permite ir al paso de pago; los métodos disponibles son efectivo, tarjeta de crédito, transferencia, tarjeta débito, combinado y otros métodos. El importe preparado no fue cobrado.
- Existe venta simple para vender conceptos sin crear producto de inventario. No se activó ni se guardó preferencia alguna.
- El historial accesible desde la cabecera no presentó datos de venta en esta cuenta vacía durante la revisión.

### Turnos y caja

- El cierre detalla fecha inicial, total de ventas, fondo, efectivo, tarjeta de débito/crédito, transferencias, devoluciones, total de movimientos y efectivo esperado.
- Permite introducir dinero real contado, observaciones y registrar un nuevo movimiento antes del cierre. El aviso explica que el efectivo esperado se puede conciliar con ingresos/retiros.
- La pantalla advierte que se debe sincronizar la información y revisar pagos pendientes antes de cerrar. No se intentó guardar/cerrar el turno.
- La sucursal define banco de apertura y banco de cierre para el turno.

### Configuración POS

| Apartado | Campos y opciones observadas |
|---|---|
| Negocio | RNC, nombre, ciudad/provincia, dirección, precisión decimal, correo/teléfono/sitio, sector, logo; multimoneda; turnos; cuentas contables de entradas y salidas de efectivo |
| Sucursal actual | Nombre, numeraciones de ventas/devoluciones/recibos/gastos, almacén, lista de precios, nombre visible y contacto en tirilla, usuarios habilitados, banco por tarjeta débito/crédito/transferencia/efectivo, cuenta base y banco de cierre del turno, centro de costo y vendedor predeterminados, ventas pendientes/prefijo, venta simple |
| Sucursales | Lista de terminales con numeración, almacén y acciones; alta de sucursal |
| Vendedores | Alta/administración con nombre, identificación, observaciones y acciones |
| Métodos de pago | Activa efectivo, tarjeta de crédito, transferencia, tarjeta débito y combinado; permite añadir método con nombre, indicaciones, cuenta bancaria y QR |
| Preferencias de venta | Propina como impuesto legal local |
| Plantilla de impresión | Diseños clásico/minimalista/detallado, papel 80/57 mm, interlineado estándar/reducido, márgenes, fuente clásica/moderna/compacta, tamaño pequeño/mediano/grande, frase sugerida, vista previa, impresión de prueba y secciones configurables: logo, vendedor, descripción, referencia, precio unitario, unidad, impuestos incluidos, total de líneas/productos, pie y QR/imagen |
| Balanza | Perfil de balanza y conexión al puerto del dispositivo para leer peso del producto durante la venta. No se activó el hardware |
| Cuenta/plan | Estado del plan, facturación electrónica, perfil, consumo y accesos a POS Windows; no se cambiaron |

## Comparación con la implementación actual

OJunnySyS ya tiene catálogo con SKU/barcode, stock agregado y por almacén, búsqueda POS filtrada por el almacén de la terminal, cliente, vendedor asignable con nombre snapshot y vendedor predeterminado validado por terminal, cobro por medios configurables y combinado, cajas y arqueos por terminal, transferencias auditables, recepciones por almacén, movimiento de entrada/retiro, cierre con efectivo contado/diferencia, historial, ventas idempotentes y PWA. El impuesto de cada producto hereda la tasa de la empresa o define una propia (incluido 0 % exento); cada venta guarda la tasa usada por línea para preservar sus comprobantes históricos. Las órdenes de compra admiten una tasa por línea, conservan el subtotal/impuesto/total y guardan los importes históricos sin alterar órdenes ya existentes. Cada medio de pago tiene una cuenta contable de activo configurable; el asiento distribuye el débito entre esas cuentas y la línea de cobro guarda un snapshot para preservar el destino histórico. Cada venta conserva snapshots de método/importes; el arqueo suma únicamente las partes en efectivo y los reportes y recibos muestran cada medio. La migración convierte ventas existentes a un pago histórico preservando importes, método y asignación contable. La venta es transaccional: saldo del almacén, saldo global, ledger, venta y turno se escriben coordinadamente. El POS muestra un estado de carga explícito mientras consulta terminales e inventario. El recibo también permite configurar diseño clásico/minimalista/detallado, ancho de papel, tipografía, tamaño, márgenes, densidad de líneas y visibilidad del precio unitario/importe por artículo; estas preferencias se guardan por empresa y se aplican en la vista imprimible.

La revisión confirma que los siguientes trabajos son concretos y necesarios:

1. **Configuración POS por empresa y terminal**: gestión de terminales y almacenes, selección de almacén y lista de precios predeterminada por terminal, vendedor predeterminado validado, usuarios permitidos y stock por ubicación ya están implementados; faltan numeraciones, centro de costo, datos del comprobante por sucursal y destinos de pago, separando configuración global y configuración de sucursal.
2. **Medios de pago configurables**: implementados por empresa con tipo, instrucciones, datos de cuenta, payload QR opcional y cuenta contable de activo; medios configurables se pueden activar/desactivar, el POS divide el importe entre hasta diez medios y valida el total y la cuenta contable en servidor. Reportes, recibos, asientos y arqueo usan el detalle inmutable de cada medio; los históricos se migran preservando la asignación inicial. Pendiente: generar/mostrar QR gráfico y conciliar cuentas con bancos externos.
3. **Vendedores vinculados a ventas**: implementados como rol de usuario asignable, selección en POS, validación server-side del usuario activo dentro de la empresa y snapshot del nombre en venta/recibo/historial; el informe incluye ventas e ingresos por vendedor. Pendientes: comisiones, metas y filtros por vendedor.
4. **Preferencias de venta**: ya se admite descuento porcentual por línea con autorización de rol y snapshots contables. Faltan venta rápida, propinas, preferencias fiscales locales, monedas y ventas pendientes, siempre con validación transaccional.
5. **Diseñador de recibo**: presets, ancho térmico/A4, densidad/márgenes, tipografía, precio unitario/importe, cliente/SKU/impuesto y mensaje ya están en configuración; siguen pendientes orden/visibilidad de más campos, QR, vista previa en vivo y prueba de impresión.
6. **Caja por terminal**: implementado con turnos simultáneos por terminal, entradas/retiros, arqueo e informes; los pagos en efectivo a proveedores salen de la caja seleccionada.
7. **Dispositivos**: interfaz de extensión para balanza, lector y futuras impresoras; degradación limpia cuando el navegador/dispositivo no es compatible.
8. **Caja de auditoría/reportes**: cierres por operador/terminal, ventas por método y vendedor, conciliación y trazabilidad de cambios.
9. **Contabilidad de partida doble**: catálogo de cuentas con plantilla base por empresa, asientos manuales balanceados, libro diario y balance de comprobación. El checkout genera el asiento de venta y su costo; recepciones y pagos a proveedores generan asientos de inventario, impuestos y cuentas por pagar. Las devoluciones registran reversos de ingreso/ITBIS y costo/inventario; el asiento acredita cartera hasta el saldo abierto y acredita la cuenta de caja/banco para el reembolso restante. El reembolso en efectivo exige turno abierto y reduce el arqueo. Cada producto mantiene costo promedio ponderado y el informe calcula importes netos de notas de crédito. Pendientes: movimientos manuales/cierres de caja contables, anulaciones directas de ventas y activos. La contabilidad sigue incompleta y no debe presentarse aún como libro contable integral.

## Validación end-to-end local aislada (27/11/2026)

Se usó una base MySQL exclusiva de pruebas, sin tocar la empresa local principal ni generar pagos externos:

- Compra: 5 unidades a RD$100, ITBIS 18 %, total RD$590. La recepción de 2 y luego 3 unidades dejó stock en 5 y generó asientos balanceados por RD$236 y RD$354; el pago de proveedor por transferencia dejó cuentas por pagar en cero.
- POS: fondo de prueba RD$1,000, venta de una unidad a RD$250 + RD$45 de ITBIS y cobro efectivo total RD$295. La existencia bajó de 5 a 4; el efectivo esperado y contado fue RD$1,295 y la diferencia del cierre quedó en cero.
- Balance: se detectó y corrigió la orientación de saldos acreedores; el balance de comprobación quedó en RD$885 débito y RD$885 crédito.
- Defectos detectados y corregidos: enlaces numéricos que conservaban valores iniciales, `InputNumber` enlazado a un índice de diccionario que terminaba el circuito Blazor, lectura `DateOnly` incompatible con el lector MySQL y orientación invertida en el balance. Los valores numéricos se unificaron en `NumericInput`, y las fechas se convierten entre `DateOnly` y `DateTime` en el límite de persistencia.

Las ventas, órdenes, cierres, artículos y pagos descritos arriba pertenecen solo a la base de prueba local. La cuenta de Alegra se mantuvo en modo lectura durante esta revalidación.

## Revisión visual pendiente

La captura del área de Caja mostró controles pegados, un formulario de fondo inicial sin separación y el menú nativo del selector con esquinas cuadradas. Se corrigió la distribución de caja, la separación entre importe y acción, los estados responsivos y la apariencia redondeada de los selectores y campos. El popup de opciones sigue siendo el menú nativo del navegador/sistema y puede conservar sus esquinas propias. El resto de los módulos requiere una revisión visual pantalla por pantalla; la auditoría funcional anterior no implica que cada subapartado esté ya implementado.

Las siguientes entregas de código deben mantener el monolito modular .NET/Blazor/MySQL, tenant scoping en índices y relaciones, API/casos de uso separados del UI, migraciones compatibles, snapshots inmutables para datos históricos y operaciones financieras idempotentes. No se debe llamar “factura fiscal electrónica” a una impresión POS sin integración DGII validada.

## Fuera de alcance observado o sin acceso

El plan de prueba mostró módulos Nómina, portal de clientes y Alegra Ventas como soluciones adicionales. La opción de POS Restobar estaba disponible como activación y no se activó. Los reportes fiscales listaban 606, 607, 608, IT-1, impuestos/retenciones e IR-17, pero no se generó ni transmitió ninguna declaración. Facturación electrónica aparecía desactivada. No se hicieron cambios a la configuración del negocio, usuarios, pagos o plan.

## Ampliación de auditoría de reportes (27/11/2026)

Se recorrieron reportes contables y administrativos dentro de la cuenta de prueba, manteniendo la navegación en modo lectura:

- **Estado de situación financiera**: corte, comparación con período/año anterior, análisis vertical, variación absoluta y relativa, detalle por cuentas y enlace desde cada renglón al mayor filtrado por cuenta. Categorías observadas: efectivo, cuentas por cobrar, impuestos, inventario, activos fijos, cuentas por pagar, obligaciones, impuestos, capital, reservas, resultados y ajustes iniciales.
- **Estado de resultados**: filtro de período, centro de costos, vista detallada, descarga, comparativos y agrupación por conceptos de ingreso/gasto (ventas, costos, gastos operativos, financieros e impuestos).
- **Cuentas por cobrar y por pagar**: período requerido, bandas de vencimiento (hasta 30, 31–60, 61–90, más de 90 días y no vencidas), total pendiente, filtro y detalle por documento con fecha de creación/vencimiento, total, cobrado/pagado y saldo abierto. La cuenta no tenía documentos pendientes.
- **Valor de inventario**: fecha de corte y almacén, total valorizado y detalle de producto, referencia, cantidad, unidad, estado, costo promedio y total; incluye filtros, paginación y descarga. La cuenta presentaba el producto de prueba con 10 unidades y valor de RD$500.
- **Administrativos**: el catálogo contiene cuentas por cobrar/pagar, ingresos y compras, valor de inventario, transacciones, compras y reporte anual. Transacciones filtra período, muestra entradas/salidas y excluye transferencias entre bancos. Compras separa importes antes/después de impuestos, ofrece filtros y acceso a crear factura. El reporte anual permite seleccionar año y comparar con el anterior; resume ventas y rankings de productos, vendedores y clientes. No había transacciones de banco, compras ni ventas en el período seleccionado.
- **Financieros**: un reporte de flujo de caja con rango mensual y descarga. La vista previa no terminó de cargar durante la inspección; su desglose queda pendiente de observar.
- **Contables**: los nueve listados son estado de resultados, situación financiera, flujo de efectivo, libro diario, auxiliar por tercero, balanza de comprobación, movimientos por cuenta y movimientos agrupados. El libro diario filtra período y tipo, con asiento, estado, fecha, tercero, código, cuenta contable, centro de costo, débitos y créditos. Auxiliar por tercero pide tercero, cuenta y período; movimientos por cuenta pide cuenta y rango; el agrupado permite agrupar por cuenta y tercero. El flujo de efectivo tiene opciones tipo “Este mes” y “Generar vista previa”.
- **Fiscales**: el catálogo muestra IT-1/Anexo A, impuestos detallados, impuestos y retenciones, IR-17 y cartas de retención; 606/607/608 también se listan en el catálogo (no se generó ninguna declaración). IT-1 e IR-17 tienen “Nuevo reporte” e historial/estado; el detallado desglosa ventas, devoluciones, compras y devoluciones por tipo de impuesto, base imponible e importe; impuestos/retenciones filtra período, vista y tipo de impuesto; cartas de retención muestra estados listos/por completar y pide firma/sello para emitir. Son funciones fiscales dominicanas y requieren validación normativa y de la DGII antes de implementación o envío.
- **Para trabajar/Favoritos**: dos exportaciones: listado detallado de facturas de venta e informe para contador (ventas, gastos y otros); la categoría de favoritos estaba vacía.
- **Flujo de caja financiero**: periodo mensual y exportación. OJunnySyS ya presenta saldo inicial/final, entradas y salidas calculadas a partir de asientos publicados en cuentas de activo 10xx, con desglose por cuenta y día y exportación CSV protegida por permiso de reportes. El estado de la vista de Alegra sigue sin validar su desglose interno; este reporte propio no debe confundirse con un estado de flujo de efectivo contable indirecto.
- Se detectó que el primer intento de abrir algunos reportes devolvió pantallas de carga; se esperó la carga completa antes de registrar su estructura. No se generaron documentos, pagos ni movimientos en Alegra.

## Entrega de esta revisión

OJunnySyS ahora presenta **Estados financieros** en `/app/reports/financial-statements`: estado de resultados por rango de hasta 366 días y situación financiera a la fecha final, ambos obtenidos exclusivamente de asientos publicados y cuentas de la empresa activa. Calcula saldos normales deudores/acreedores y agrega el resultado acumulado de las cuentas de ingreso y gasto al patrimonio para comprobar la ecuación contable. El reporte muestra el estado cuadrado o una diferencia, estados vacíos explícitos y enlaces desde Contabilidad y la navegación principal. Se validó manualmente en `localhost:5144`: el módulo carga, el botón actualiza sin errores y el libro local vacío muestra importes cero y balance cuadrado. El reporte operativo también agrupa ventas completas por cliente y almacén, con subtotal, impuesto, total y número de ventas a partir del mismo conjunto filtrado por fecha, vendedor y almacén.

La vista de estados financieros incluye ahora análisis vertical por cuenta (participación respecto a ingresos o activos) y barras comparativas del estado de resultados contra el período anterior equivalente y de la situación contra el mismo corte del año anterior. Los importes se obtienen de consultas independientes al libro publicado; los cambios con base anterior cero se identifican como “Nuevo” y la comparación de situación no asigna una valoración favorable automática al aumento/disminución de pasivos o patrimonio. La pantalla se revisó visualmente en `localhost:5145` con el libro local vacío, por lo que se comprobó el diseño y el estado vacío, pero la comparación con importes contables distintos de cero requiere una prueba de datos contables aislada.

Los reportes de cuentas por pagar ya existen en Compras con bandas y saldos; el reporte de valoración está en Inventario. El crédito, abonos, antigüedad y estado de cuenta por cliente usan registros persistidos. **El ciclo de devoluciones** valida cantidades parciales, bloqueo transaccional de la venta, idempotencia, nota de crédito, restitución en el almacén original, costo histórico, aplicación contra cartera y reembolso a un medio configurado (con salida de caja si es efectivo); el tablero, reportería, estado de cuenta y libro mayor descuentan las notas de crédito. Una integración MySQL descartable ya cubre venta con descuento, reembolso en efectivo, asiento contable, reposición e idempotencia; las reglas se prueban sin usar la base principal. Falta validar NCF/e-CF con la DGII. La situación y los resultados ya incluyen comparaciones, análisis vertical y descarga CSV; siguen pendientes filtros por centro de costo, navegación desde cada cifra a sus asientos y reportes fiscales dominicanos. El flujo de efectivo operativo descrito arriba se calcula desde el libro, pero no equivale a un estado indirecto certificado ni a una declaración fiscal.

## Referencias fiscales oficiales consultadas

## Estado de cuenta por cliente

Se agregó una consulta de estado de cuenta por cliente con rango de hasta 366 días, saldo anterior al rango, ventas, cobros y notas de crédito ordenados por fecha, vencimiento, balance corrido y saldo al corte. La misma fuente sirve a la pantalla, endpoint protegido y exportación CSV; las fechas del CSV usan la zona horaria comercial. El saldo se calcula desde ventas completadas, pagos, recibos y notas de crédito persistidos; no sustituye una factura fiscal.

- [DGII: Formatos de envío de datos](https://dgii.gov.do/cicloContribuyente/obligacionesTributarias/remisionInformacion/Paginas/formatoEnvioDatos.aspx): propósito de 606/607/608/609 y guías vigentes.
- [DGII: Biblioteca de instructivos para formatos](https://dgii.gov.do/publicacionesOficiales/bibliotecaVirtual/contribuyentes/formatoEnvioDatos/Paginas/default.aspx): la DGII publica instructivos revisados en 2025–2026; el generador debe versionar el formato y sus reglas por período.
- [DGII: Declaraciones juradas](https://dgii.gov.do/cicloContribuyente/obligacionesTributarias/declaracionPagoImpuestos/declaracionesJuradasPFyPJ/Paginas/default.aspx): IT-1 e IR-17 tienen obligaciones, periodicidad y reglas distintas; no basta con copiar la interfaz del competidor.

## Entrega: bancos y conciliación (27/11/2026)

El recorrido de bancos de Alegra quedó convertido en un flujo persistido en `/app/banking` y `/app/banking/reconciliations/{id}`:

- Crear/editar/desactivar cuentas con institución, moneda, sufijo de cuatro dígitos y cuenta contable dedicada de efectivo/banco. La moneda debe coincidir con la moneda contable del tenant mientras no haya contabilidad multimoneda.
- Registrar el estado con número, rango, saldo inicial/final e importar movimientos CSV. El usuario mapea columnas de fecha, descripción, importe y referencia; se admiten coma, punto y coma, tabulador o barra vertical, fechas comunes y montos decimales habituales. Se validan tamaño y filas y se conserva solo el resultado normalizado, no el archivo original.
- Conciliar líneas bancarias con asientos publicados de la cuenta y fecha correctas. El sistema calcula saldo del libro, depósitos/créditos en tránsito, cheques/débitos pendientes y diferencia ajustada; una línea no se puede vincular dos veces ni cerrar con partidas sin conciliar o diferencia distinta de cero.
- El tenant scope, restricciones de moneda, concurrencia optimista y claves únicas impiden cruces entre empresas y duplicados de cuenta, período o línea.

Verificación: 21 pruebas de dominio y prueba real MySQL con base descartable de instalación limpia. El flujo creó cuenta, importó estado, rechazó cierre incompleto, emparejó el asiento por signo/importe, cerró con saldo cuadrado y comprobó aislamiento tenant. La base temporal se elimina al terminar. No se ejecutó la prueba contra la base principal. En este flujo revisado no se operó la cuenta de Alegra: la verificación funcional se hizo en OJunnySyS con la auditoría de Alegra ya documentada.

## Entrega: detalle de ventas y numeración (27/11/2026)

El reporte general de ventas acepta una búsqueda opcional de hasta 64 caracteres para localizar números de venta y notas de crédito relacionadas, además de sus filtros previos de período, almacén y vendedor. La tabla detalla los documentos cronológicamente y mantiene juntas las notas con su venta original; muestra subtotales, impuestos, totales con notas de crédito negativas, forma de pago, cobros y saldo pendiente actual. La exportación CSV aplica los mismos filtros y agrega un bloque de detalle documental además del resumen.

Verificación: build .NET/Blazor sin advertencias y pruebas del constructor del reporte (21/21). Los agregados siguen calculándose por fecha de emisión del documento; el saldo rotulado “actual” corresponde al estado al momento de consultar, no a un saldo histórico a la fecha del período.

## Entrega: contabilización de caja y arqueos (27/11/2026)

Las entradas y retiros manuales ahora exigen un medio de efectivo vinculado a una cuenta de caja activa y una cuenta de contrapartida distinta. Cada movimiento genera su asiento balanceado dentro de la misma transacción de base de datos y acepta una clave de idempotencia para que el reintento no duplique ni el movimiento ni el asiento. El cierre conserva el arqueo y, si el efectivo contado difiere del esperado, exige una cuenta de ingreso para sobrantes o gasto para faltantes y publica el asiento de ajuste de forma atómica.

Verificación: build web sin advertencias, 23 pruebas de dominio y prueba de integración MySQL con base desechable para verificar el movimiento y su reintento, asientos balanceados y ajuste del cierre. La apertura conserva el fondo inicial declarado; no registra una contrapartida automática para ese saldo inicial.

## Entrega: contabilización de compras y pagos de proveedores (27/11/2026)

Cada recepción, incluida la parcial, crea atómicamente un asiento por la porción recibida: débito a inventario, débito al impuesto acreditable cuando aplica y crédito a cuentas por pagar. También actualiza el costo y las existencias globales y por almacén. Los pagos al proveedor debitan cuentas por pagar y acreditan la cuenta contable predeterminada según método; los pagos en efectivo quedan asociados a su turno de caja. El reintento con la misma clave retorna el pago ya registrado sin duplicar asiento, caja ni saldo. Sigue pendiente permitir asignar por empresa cuentas contables diferentes para cada método de pago a proveedor.

Verificación: prueba de integración MySQL con base desechable: compra de 10 unidades, recepción 4+6, impuesto del 18%, dos asientos de recepción cuadrados, inventario/costo actualizados, dos pagos por transferencia, reintento del primer pago y saldo final por pagar de cero. La base principal no se usó.

## Entrega: recepción de compra idempotente (27/11/2026)

Cada lote de recepción requiere una clave única por empresa y conserva una huella canónica de sus líneas. Repetir la misma clave y el mismo contenido devuelve la compra ya recibida sin volver a incrementar existencias ni crear un segundo asiento. Reusar esa clave con otra orden o cantidades distintas se rechaza. La huella de recepción y el asiento correspondiente se guardan en la misma transacción; el formulario conserva la clave mientras termina de recargar la compra para que un corte no cause una recepción duplicada.

Verificación: la integración MySQL de compras reenvía la recepción de 4 unidades, comprueba que permanece recibida solo una vez, rechaza un reintento de 5 unidades con la misma clave y confirma que el lote siguiente de 6 unidades genera el segundo asiento esperado.

## Entrega: conciliación de inventario físico (27/11/2026)

El módulo de ajustes ahora permite registrar el conteo físico final de un producto por almacén. El servidor bloquea el saldo de la ubicación, calcula la diferencia real, trata la variación positiva al costo promedio vigente y la negativa mediante la valoración de costo promedio/unidades sin costo, y publica la contrapartida de ingreso o gasto en la misma transacción. Cada conteo conserva el valor contado, el saldo inicial/final, usuario, motivo y la clave idempotente; un conteo coincidente también queda como evidencia sin movimiento de stock ni asiento. La vista muestra la diferencia y el conteo original en el historial.

Verificación: build sin advertencias, 30 pruebas de dominio y prueba de integración MySQL aislada para conteo con faltante, sobrante, conteo coincidente, valoración a costo promedio, asientos balanceados, idempotencia y consistencia del saldo por almacén/producto.

## Entrega: descuentos por línea en POS (27/11/2026)

El POS admite descuento porcentual por producto con permiso validado en el servidor para Administrador o Gerente. El descuento queda guardado con cada línea y no depende del precio actual del catálogo; el subtotal bruto, el descuento, la base neta, el impuesto y el total se presentan en el cobro y el recibo. Los asientos de venta reconocen el ingreso neto y el impuesto sobre esa base. En devoluciones parciales se preserva el porcentaje original y se distribuyen los centavos acumulados de subtotal e impuesto para que las devoluciones sucesivas no generen crédito de más; devolver un artículo gratuito también repone su inventario.

Verificación: compilación Blazor sin advertencias, 32 pruebas de dominio y prueba de integración MySQL en base descartable: gerente con descuento del 10% sobre producto gravado, subtotal neto de RD$90, impuesto de RD$9, reintento idempotente, rechazo de cambios a la misma clave y rechazo de un cajero sin permiso. Después de actualizar la tasa del catálogo, se devolvió la venta con su impuesto histórico; se comprobó la nota de crédito, el reembolso de RD$99 una sola vez, la reposición en almacén, y el asiento balanceado (ingreso RD$90, impuesto RD$9 y salida de caja RD$99). También se validó en dominio el reparto de centavos a través de devoluciones parciales. La migración quedó aplicada en la base local de Laragon.

## Revisión complementaria de POS y reportería (29/11/2026)

La navegación de la cuenta de prueba confirmó que la reportería está organizada por categorías: ventas, administrativa, financiera, contable, fiscal, tareas y favoritos. La categoría financiera muestra el reporte de flujo de caja; el estado vacío de la cuenta limita la verificación de su desglose. El catálogo de almacenes expone transferencias entre ubicaciones y los formularios de alta incluyen nombre, dirección y observaciones. No se guardaron datos en estas pantallas.

En la configuración POS se confirmó la configuración de sucursales/terminales, medios de pago, vendedores, preferencias de venta, secuencias, almacén, lista de precios, banco por medio, usuario asignado, centro de costo, vendedor predeterminado y venta simple. El diseñador de recibos permite papel de 57/80 mm, tipografía, tamaño, densidad, márgenes, contenido por campo, logo/QR e impresión de prueba. La pantalla de OJunnySyS ya ofrecía papel, diseño, tipografía, tamaño y visibilidad de varios campos, pero desde el atajo POS no permitía editar márgenes o mensajes ni comprobar el resultado antes de guardar. Se añadió esa edición y una vista previa de muestra al atajo existente, usando la configuración por empresa ya persistida. El logo/QR y la impresión física desde navegador siguen pendientes de implementación y validación con dispositivos.

La cuenta de prueba mantenía un turno abierto. La revisión no hizo ventas, movimientos de caja ni cierres. El cierre de turno y la impresión física requieren validar hardware/permisos fuera de esta lectura, así que se mantienen como trabajo pendiente.

## Entrega: listas de precios en catálogo y POS (29/11/2026)

Se agregaron listas de precio por empresa con nombre único normalizado, descripción, activación, control de concurrencia y precio opcional por producto. Si no hay precio específico se aplica el precio general del producto. El POS web y la PWA permiten elegir lista antes de añadir artículos, recuperan los precios desde el servidor, conservan la selección en borradores cifrados y la bloquean mientras exista una orden cargada. El cobro valida de nuevo que la lista esté activa dentro de la empresa, aplica el precio del servidor (sin aceptar precios enviados por el navegador) y guarda el identificador y nombre históricos en la venta y su recibo. La conversión de cotización no admite otra lista y conserva los precios aceptados.

La pantalla `/app/products/prices` permite crear, editar, activar/desactivar listas, buscar productos y fijar o restablecer precios con control de revisión. Las rutas administrativas requieren `CatalogWrite`; la ruta de lectura de POS requiere `Checkout`. La migración `20261216000000_PriceListsAndSalePriceListSnapshot` crea las tablas e índices únicos por tenant y las claves foráneas compuestas que impiden referencias cruzadas entre empresas.

Verificación: compilación Release de toda la solución sin advertencias, Tailwind reconstruido, 48 pruebas de dominio superadas y `dotnet ef migrations has-pending-model-changes` sin cambios pendientes. El `.env` de conexión no está presente en el repositorio local; por eso no se ejecutó contra Laragon ni contra la base principal una prueba de persistencia MySQL, ni se aplicó la migración a esa base desde esta sesión.

## Entrega: vendedor predeterminado por terminal POS (29/11/2026)

Cada terminal ahora admite un vendedor predeterminado en su configuración. El selector solo ofrece usuarios confirmados y activos con rol/permisos de venta en la empresa; la misma regla se vuelve a comprobar en el servidor al guardar. El POS web y la PWA preseleccionan ese vendedor al elegir terminal y en la siguiente orden, pero el cajero aún puede sustituirlo. Ventas, recibos e informes existentes conservan sus snapshots y no se reescriben.

La migración `20261217000000_PosRegisterDefaultSeller` agrega el valor nullable para conservar terminales existentes; si el vendedor se desactiva, deja de preseleccionarse y el servidor rechazará cualquier venta nueva asignada a ese usuario. Se añadió revisión optimista a los cambios de configuración. La persistencia MySQL no se pudo probar contra Laragon en esta sesión por falta de cadena de conexión configurada en este checkout.

Se implementó después un reporte de flujo de efectivo propio desde asientos publicados: saldo inicial previo al período, entradas/salidas y saldo final por cuenta 10xx, además del acumulado diario. La página está enlazada desde navegación y estados financieros, y el CSV incluye resumen, cuentas y días bajo `ReportsRead`. La compilación Release y 44 pruebas de dominio pasaron. Se añadió una prueba de integración MySQL que comprueba saldos y excluye cuentas por cobrar, pero no pudo ejecutarse en esta sesión porque no existe el archivo local `.env` requerido por el script aislado de Laragon; la prueba sí compila. El reporte es una vista de caja/bancos basada en el libro y no una declaración de flujo indirecto ni un informe fiscal certificado.

## Validación visual de Alegra POS (29/11/2026)

Se abrió la cuenta de prueba existente en `pos.alegra.com/#/` y se inspeccionó sin registrar ventas, editar configuración ni cerrar el turno abierto. La pantalla de venta muestra selector de lista de precios y numeración fiscal, cliente, alta rápida de cliente/producto, búsqueda por código de barras, venta simple, vista previa de impresión y ajustes de venta rápida con método de pago y vendedor predeterminados. También se observó el turno abierto y la selección de caja/sucursal en la franja inferior.

El panel de sucursales permite administrar una sucursal por configuración propia: numeraciones de venta, recibo de caja, gasto y devolución; almacén y lista de precios; datos personalizados del comprobante; asociación de usuarios (incluida la opción Todos); cuentas bancarias para débito, crédito y transferencia; banco base y banco de cierre del turno; vendedor y centro de costo predeterminados; y habilitación de ventas pendientes con prefijo y venta simple. Estas observaciones concretan las brechas que debemos cubrir en OJunnySyS: numeraciones por documento, cuentas/bancos por método, centro de costo y texto/datos impresos por sucursal.

La plantilla imprimible observada ofrece diseños Clásico, Minimalista y Detallado, papel de 80/57 mm, interlineado estándar/reducido, márgenes y secciones de diseño, letra y contenido, con previsualización y prueba de impresión. OJunnySyS ya guarda opciones de diseño, tamaño y márgenes del recibo; falta contrastar con este flujo si se requiere edición de contenido por terminal y validación con impresora física. También se observaron secciones de vendedores, métodos de pago, preferencias de venta, numeraciones, impuestos, usuarios/roles y configuración de balanza; las funciones de Alegra que dependen de permisos externos, hardware o e-CF deben verificarse por separado antes de declararlas equivalentes.

## Entrega: usuarios habilitados por terminal POS (29/11/2026)

Cada terminal permite conservar la opción abierta “Todos” o restringir la operación a usuarios activos de la empresa. La configuración se administra junto al almacén y vendedor predeterminado, con control optimista de revisión y tabla relacional multiempresa. POS web, PWA y caja solo enumeran terminales permitidos; el servidor comprueba la asignación antes de abrir el turno, crear/cancelar ventas pendientes y cobrar, también antes de devolver un resultado idempotente. El vendedor predeterminado no puede quedar fuera de la lista restringida. Los terminales existentes migran a “Todos” porque no reciben filas de restricción.

Verificación: build Release sin advertencias; 51 pruebas de dominio y 11 de aplicación aprobadas; migración `20261218000000_PosRegisterUserAssignments` y snapshot sin cambios pendientes. Se amplió la prueba MySQL de integración para rechazar el cobro de un usuario no asignado, pero las 13 pruebas MySQL se omitieron en esta sesión al no estar definida `OJUNNYSYS_TEST_CONNECTION`; la migración tampoco se aplicó a la base de Laragon.

## Entrega: lista de precios predeterminada por terminal POS (29/11/2026)

La sucursal puede usar una lista activa de la misma empresa como selección inicial. POS web y PWA la seleccionan al abrir o cambiar de terminal; el cajero puede escoger otra lista o el precio general antes de añadir productos. La selección viaja con el cobro y la venta guarda el snapshot ya implementado. La desactivación de una lista usada por una terminal se rechaza hasta cambiar su configuración; creación de terminal y desactivación de listas bloquean la fila de empresa para evitar carreras de configuración.

La migración `20261219000000_PosRegisterDefaultPriceList` agrega una relación nullable multiempresa; los terminales previos conservan precio general. Verificación: build Release sin advertencias, 52 pruebas de dominio y 11 de aplicación aprobadas, migración y script MySQL generado correctamente, EF sin cambios pendientes. Las 13 pruebas de integración MySQL se omitieron porque no está configurada `OJUNNYSYS_TEST_CONNECTION`; no se aplicó la migración a Laragon.

## Entrega: cuentas bancarias por medio de pago y terminal POS (29/11/2026)

La configuración de cada terminal ahora permite asignar a métodos de tarjeta, transferencia y otros una cuenta bancaria activa de la misma moneda de la empresa. En el cobro el servidor resuelve la cuenta contable del banco seleccionado y la usa para generar el asiento; si el medio no tiene una asignación por terminal conserva la cuenta contable configurada en el medio de pago. La cuenta bancaria y su nombre quedan registrados como snapshot en cada pago de venta; las asignaciones configuradas impiden desactivar el banco hasta retirarlas. Se validan método, tenant, moneda y cuenta contable al guardar, y el destino vuelve a comprobarse en el cobro.

La migración `20261220000000_PosRegisterPaymentDestinations` crea la relación por terminal/medio de pago y agrega datos históricos nullable al pago para no alterar ventas existentes. Verificación: build Release sin advertencias; 53 pruebas de dominio y 11 de aplicación aprobadas; 1 prueba MySQL de integración pasó y 13 quedaron omitidas por faltar `OJUNNYSYS_TEST_CONNECTION`; EF confirmó que no hay cambios de modelo pendientes y generó un script MySQL que se inspeccionó. La migración no se aplicó a Laragon porque el checkout no tiene definida una base de pruebas descartable; no se modificó la base del usuario.

## Entrega: series internas por terminal POS (30/11/2026)

Cada terminal configura prefijos independientes y un ancho de secuencia para ventas, devoluciones, recibos de caja y gastos. Los contadores son independientes por terminal y se consumen dentro de la misma transacción que guarda la operación; los reintentos idempotentes devuelven el documento existente sin gastar otro número. La serie de caja también cubre abonos a proveedores y anticipos cuando se pagan desde un turno abierto; los abonos de cuentas por cobrar muestran su número de recibo en el estado de cuenta. El formulario muestra el próximo número de cada serie, y modificar el prefijo conserva el contador.

La migración `20261221000000_PosTerminalDocumentNumbering` inicializa los prefijos a partir del código de cada terminal y da identificadores únicos a movimientos históricos antes de crear índices únicos. Verificación: build Release sin advertencias; 55 pruebas de dominio y 11 de aplicación aprobadas; EF sin cambios de modelo pendientes y script MySQL generado e inspeccionado. Las pruebas MySQL específicas de secuencias se añadieron a la suite de integración, pero 13 pruebas siguen omitidas en esta sesión al faltar `OJUNNYSYS_TEST_CONNECTION`; esta migración no se aplicó a Laragon.

Estas son secuencias internas del ERP. Los folios fiscales autorizados y la integración e-CF/DGII requieren una configuración fiscal independiente y siguen pendientes.

## Entrega: centros de costo por terminal POS (30/11/2026)

Se añadió un catálogo multiempresa de centros de costo con códigos únicos, descripción, activación y control de concurrencia. Cada terminal permite seleccionar un centro activo predeterminado; el servidor valida su empresa al configurar y asignar, y bloquea la desactivación mientras siga vinculado a una caja activa. Al registrar una venta, las líneas del asiento de partida doble guardan el identificador y una copia del código/nombre, incluso si más tarde se cambia el nombre del centro. El libro diario expone la dimensión y la administración tiene acceso directo desde Contabilidad.

La migración `20261222000000_CostCentersAndRegisterDefaults` agrega el catálogo, asignación opcional por terminal y snapshot nullable en líneas para conservar asientos anteriores. Verificación: build Release sin advertencias, EF sin cambios pendientes y script MySQL generado e inspeccionado; la prueba de integración que crea centro, configura una terminal y comprueba todas las líneas del asiento fue compilada, pero las 13 pruebas MySQL fueron omitidas al faltar `OJUNNYSYS_TEST_CONNECTION`. No se aplicó la migración a Laragon.

## Entrega: datos del comprobante por sucursal POS (30/11/2026)

La configuración de cada terminal permite definir nombre comercial, identificación fiscal, teléfono, dirección y mensajes superior/inferior propios para el recibo; un campo vacío hereda su equivalente de la empresa. Los recibos consultan los datos de la terminal guardada en cada venta, incluso para ventas sin turno de efectivo y para ventas a crédito. La edición queda en la configuración de sucursales y el POS ofrece un acceso directo junto a los ajustes rápidos de diseño general. Los cambios de terminal conservan concurrencia optimista y el servidor limita y normaliza cada campo.

La migración `20261223000000_PosRegisterReceiptDetails` agrega campos nullable para que los terminales actuales hereden los datos generales. Verificación: build Release de la solución sin advertencias, pruebas de dominio y aplicación previas aprobadas; la nueva prueba de dominio comprueba normalización y límites, y la prueba MySQL de venta comprueba que el recibo obtiene el nombre/mensajes propios de la caja, pero queda omitida al no estar configurada `OJUNNYSYS_TEST_CONNECTION`. EF confirmó modelo sin cambios pendientes; el script MySQL aún se inspecciona. No se aplicó a Laragon.

## Entrega: formato de recibo por terminal POS (30/11/2026)

Se agregaron sobrescrituras opcionales por caja para papel (58/80 mm o A4), diseño, tipografía, tamaño, márgenes, interlineado y visibilidad de cliente, SKU, impuestos, precio unitario e importe por línea. Cada selector permite heredar la configuración de la empresa; los datos se validan en dominio y se resuelven en el recibo de la venta usando la terminal guardada. Se conserva el diseño global como valor predeterminado y existe un acceso desde el POS a la configuración de sucursales.

La migración `20261224000000_PosTerminalReceiptLayout` añade doce columnas nullable a terminales existentes. Verificación: build Release sin advertencias, 57 pruebas de dominio y 11 de aplicación aprobadas; la suite de integración informa 1 aprobada y 13 omitidas porque falta `OJUNNYSYS_TEST_CONNECTION`. La prueba agregada verifica el snapshot de identidad y formato en un recibo MySQL cuando se configure una base descartable. EF no detecta cambios pendientes; el script MySQL generado confirma solo columnas nullable. No se aplicó la migración a Laragon.

## Entrega: reporte de ventas y utilidad por centro de costo (30/11/2026)

La ruta `/app/reports/cost-centers` presenta ingresos netos, costo de ventas y utilidad bruta para el período, con desglose por centro, ventas contadas, total y exportación CSV. Se enlaza desde Reportes y Estados financieros y exige `ReportsRead`. El repositorio agrupa únicamente asientos publicados de ventas/notas de crédito de la empresa activa. Las devoluciones heredan el identificador y snapshot del centro de la venta original, por lo que revierten ingreso y costo en la misma dimensión; el impuesto no se suma como ingreso. Los períodos futuros, invertidos o mayores de 366 días se rechazan.

Verificación: `dotnet build OJunnySyS.slnx --configuration Release --no-restore` compiló toda la solución con 0 advertencias y 0 errores; `dotnet test OJunnySyS.slnx --configuration Release --no-build` pasó las 57 pruebas de dominio y 11 de aplicación y marcó 13 pruebas MySQL de integración como inconclusas por faltar `OJUNNYSYS_TEST_CONNECTION`. La prueba MySQL del reporte y la devolución quedó añadida y compiló, pero su consulta no se ejecutó en esta sesión. No se cambió la base de Laragon. No se requiere migración porque reutiliza el snapshot de centros de costo existente.

## Entrega: medio de pago predeterminado por terminal POS (30/11/2026)

Cada terminal permite asignar un medio de pago inicial; el POS web y la PWA lo preseleccionan al abrir la terminal o cambiar de caja, pero el cajero puede cambiarlo antes de cobrar o dividir el pago. La configuración rechaza medios inactivos o de otra empresa; una forma de pago predeterminada no se puede desactivar hasta reasignar las terminales que la usan. El campo se agrega como nullable para que terminales existentes sigan usando efectivo. Este flujo corresponde al método predeterminado descrito por la [guía oficial de venta rápida de Alegra POS](https://ayuda.alegra.com/col/venta-rapida-en-pos).

La migración `20261225000000_PosRegisterDefaultPaymentMethod` agrega la columna nullable, FK compuesta por empresa e índice. Verificación: build Release de la solución con 0 advertencias/errores; 58 pruebas de dominio y 11 de aplicación aprobadas; EF informa que no hay cambios de modelo pendientes y se generó el SQL idempotente. La prueba MySQL que verifica lectura del valor y bloqueo de desactivación quedó añadida y compiló, pero las 13 pruebas de integración se omitieron al no estar definida `OJUNNYSYS_TEST_CONNECTION`; la migración no se aplicó a Laragon.
