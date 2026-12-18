# Navegación por tareas y validación de venta

QA local sobre cae31a41dd37d263e31712a0996cf2594a6e74d1 con ediciones locales. Alcance de la [comparativa](comparativa-alegra-rd.md) y [matriz de rutas](closure-matrix.csv). Esta ronda no sustituye la aceptación de las 62 rutas.

| Etapa | Estado | Evidencia y próximo criterio |
|---|---|---|
| Gestión empresarial | Implementado y probado parcialmente | TaskLinks usa los destinos del catálogo autorizado. Gerencia accede a Reportes e Inventario. Solo administración de plataforma ve Cambiar empresa. Falta cambiar entre dos empresas sintéticas y probar el aislamiento tras el cambio. |
| POS, turnos, devoluciones, pagos y exportación | Probado parcialmente | Apertura, venta en efectivo, recibo, impresión solicitada y CSV. Quedan devolución con deterioro C-07, precio manual C-09, pagos divididos en espera, permisos de cartera C-08 y arqueo final. |
| Inventario fraccionario | Pendiente C-11 | Movimiento entero comprobado. El esquema sigue en enteros. Validar migración y circuito completo con 2.5 cm antes de habilitar fracciones. |
| Compras | Implementado parcialmente | Repetir orden, recepción, stock, factura, asiento y pago con la misma referencia. |
| Bancos | Pendiente C-12 | Validar conciliación, restauración e integridad por documento. |
| Contabilidad | Probado parcialmente | Asiento automático balanceado en MySQL. Falta C-06, fechas y períodos cerrados. |
| CRM | Implementado parcialmente | Fichas, tareas y segmentos pendientes de aceptación completa por rol. |
| Reportes por módulo | Probado parcialmente | Venta filtrada, PDF y CSV. Pendientes Caja y Cartera, devoluciones, negativos y controles por rol. |
| Fiscal RD | Bloqueado para validación externa | No se emitió e-CF ni se usó certificado. |
| Nómina | Pendiente | Delimitar reglas y permisos antes de incorporarla. |
| IA | Pendiente | Definir casos permitidos y límites por empresa. |
| Restaurante | Pendiente | Mesa, cuenta y comanda por estación antes de liquidar con el checkout existente. |

## Trazabilidad

MySQL 8.4.3 local en 3329, OJunnySyS_E2ETests. Servidor en 5339. Evidencias en D:/OJunnySyS-QA-5339/shell-final y pruebas instrumentadas en D:/OJunnySyS-QA-5339/proof/navigation.spec.js. No ejecutar las pruebas de venta contra datos reales.

Dos ventas sintéticas independientes de CAF-001, V-MAIN-000001 y V-MAIN-000002, redujeron existencias de 24 a 23 y luego a 22. Cada venta incluye RD$480.00 más RD$86.40 al 18%, cobro de RD$566.40. El documento A4 es la representación de la misma venta. El CSV filtrado por número contiene una transacción. En asiento.txt, débito en caja por 566.40 y costo por 240.00, crédito en ventas por 480.00, impuestos por 86.40 e inventario por 240.00. Total por lado 806.40.

El escenario instrumentado de cobro termina en el recibo. No certifica el arqueo final aunque su nombre heredado mencione el cierre. Se revisó el asiento en MySQL, sin validar su vista de diario. El cajero recibió /account/denied al pedir /app/reports. Se usaron capturas a 1366 y 390 con Chromium.

## Ejecución

- Tailwind CLI 4.3.5 y dotnet build src/OJunnySyS.Web -c Release --no-restore -m:2 en copia de D, cero avisos y errores.
- Playwright con proof.config.js y selección QA-shell sale para el cobro previo a la corrección del evento Cerrar. Se conservó el mismo documento al repetir la verificación.
- Última compilación, selección QA-shell report|QA-shell nav|selector de tareas, 5/5 aprobados. Incluye el cierre móvil con entrada a Facturación y control de ancho. Prueba tenantQA en company.spec.js, 1/1, abre administración y encuentra la empresa. PDF A4 de una página revisado tras corregir el fondo.
- git diff --check sin errores. Sin suite completa, despliegue o push.

## Configurar página en recibos, facturas y diseñador

| Caso | Estado | Resultado |
|---|---|---|
| POS y reimpresión | Probado en Chromium | V-MAIN-000003, tres artículos y nombre largo. RD$805.00 + RD$144.90 = RD$949.90. Un pago, un asiento y tres movimientos. RD$1,000.00 recibidos y RD$50.10 de cambio introducidos y calculados para la copia. No se conserva el importe entregado en la venta. |
| Preferencia de empresa | Probado | Impresión rápida, 78 mm con márgenes 4 y 2 mm, área útil 72 mm. La reimpresión automática conservó el ajuste. Vista móvil de 390 sin desborde horizontal. |
| Plantillas | Probado parcialmente | Diseño guardado con 78 mm y recuperado tras recarga. Pendiente validar cada diseño personalizado, roles y terminales con valores sobreescritos. |
| Formatos de recibo | Probado | PDF de 78 y 80 mm, rollo de 76, hoja de 130 × 240, Carta, A4 y Legal horizontal. Una página por formato, revisada con pdfinfo y pdftoppm. |
| Factura | Probado | PDF A4 y copia de 78 mm de la misma venta en una página cada una. |
| Impresión física | Pendiente | Verificar área efectiva, avance y corte en el modelo de impresora del cliente. No se configuró hardware. |

Evidencias en D:/OJunnySyS-QA-5339/thermal. Pruebas locales de Playwright en proof/thermal.spec.js. Se ejecutó thermal-sale una vez para crear el caso. Última ejecución con filtro thermal-pdf, pageconfig y format-, 4/4. Compilación Release sin errores ni avisos. No se utilizó e-CF. El siguiente paso es validar documentos de muchas páginas y el ancho físico con el controlador real, además de definir la persistencia del efectivo entregado en el checkout.

## Inventario funcional ampliado · 18 de diciembre

Referencia de familias y funciones comunicadas de SJ ERP. No se localizó un listado individual de formularios e informes en las ubicaciones autorizadas consultadas. Las filas siguientes son tareas de referencia y no nombres de archivos supuestos. No se abrió código de terceros. Las rutas son relativas a /app.

| Área y tareas | Tipo | Correspondencia, prueba y límite |
|---|---|---|
| Facturación rápida, documentos relacionados, notas y cobros | Núcleo | pos, sales, receipts, receivables. StoreService y EfSalesRepository. Casos de venta y arqueo más abajo. C-08 por acción y C-09 precio manual pendientes. |
| Inventario, movimientos, ajustes, traslados, comparación con mayor | Núcleo | products, inventory/adjustments, inventory/warehouses y EfInventoryOperationsRepository. Validar traslado con mayor y completar C-11 desde 2.5 cm hasta devolución. |
| Compras, proveedores, solicitudes, pedidos, facturas, anticipos, cuentas por pagar, reportes | Núcleo | purchase-requests, purchases, suppliers, purchase-invoices, supplier-advances, payables. Pendiente recepción a pago con stock, diario e informe vinculados. |
| Tesorería, instrumentos, bancos y conciliación | Núcleo | banking y banking/reconciliations, BankingService. Pendiente C-12 restauración y conciliación por documento. |
| Contabilidad, posteo, reversión, cierres, resultados, flujo de efectivo | Núcleo | accounting, accounting/periods, reports/financial-statements, reports/cash-flow, AccountingService. Falta validar C-06 y reversión por período. |
| CRM, clientes, interacciones, oportunidades y tareas | Núcleo | customers, crm, crm/segments. CrmService y CustomerService. Pendiente aceptación completa de ficha a venta. |
| Configuración, empresa, accesos, flujos de aprobación y auditoría | Núcleo | workspace, users, settings, audit, TenantUserService. Pruebas de acceso parcial. Falta comprobar excepciones de rol y aprobaciones. |
| Reportes por módulo y formatos | Núcleo | reports, reports/designer, ReportTemplateService. Evidencia PDF anterior. Pendiente inventario nominal de reportes. |
| Reclutamiento y RRHH | Opcional · primer recorrido probado | /app/hr/recruitment. Criterios originales. Crear vacante con plazas, candidatura única, etapas auditables, entrevista y evaluación humana, oferta y contratación transaccional. Crear o enlazar un solo borrador de empleado sin alta en nómina. Validar concurrencia de última plaza, empresa, permisos y móvil. |
| Adjuntos privados, portal de empleo, comunicaciones, reportes de selección | Integración o extensión | Pendientes. Sin envíos, puntuación automática o publicación de expedientes. |
| Nómina | Opcional | Pendiente separar datos laborales, autorización, cálculo y contabilización. |
| Restaurante | Opcional | Mesa, cuenta, comanda, checkout y recetas pendientes. |
| Producción | Opcional | Órdenes, insumos y producto final por contrastar. |
| Taller | Opcional | Orden de trabajo, piezas y servicio por contrastar. |
| Salud | Sujeto a habilitación | Alcance y acceso a información sensible por definir. |
| Escuela e instituto | Opcional | Matrículas y cobros por contrastar. |
| Bienes raíces | Opcional | Inmuebles y contratos por contrastar. |
| Financieras | Sujeto a habilitación | Operación y requisitos pendientes, sin integración. |
| Gasolinera | Sujeto a habilitación | Terminal, despacho y conciliación por contrastar. |
| IA | Integración | Sin habilitar. No se utilizará para decidir o calificar postulantes. |
| Interfaces y conectores | Integración | Inventario y permisos por proveedor pendientes. No se conectaron servicios externos. |
| Web y móvil | Núcleo | Blazor, PosClient y PWA. Pruebas focales de 390 y 1366. Falta validar el resto de rutas y operación sin conexión. |

## Caja, cobros y devoluciones · 18 de diciembre · base cae31a4 con cambios locales

Sustituye la nota anterior sobre efectivo manual en la copia. El POS registra CashReceived por pago en efectivo. El cambio histórico se calcula como entregado menos aplicado, con dos importes inmutables. El efectivo en blanco se anuncia como pago exacto. Los datos antiguos permanecen nulos y no se solicita un valor para reimprimir.

| Ruta o control | Resultado | Evidencia y alcance |
|---|---|---|
| /app/pos | Probado | Cajero a 390, V-MAIN-000008. Efectivo 200 de 300, cambio 100, Otro 366.40. El importe de la segunda línea se recalculó a 366.40. |
| /app/receipts/{SaleId:guid} | Probado | Gerente reimprime sin nuevo cobro. V-MAIN-000003 anterior sin entregado ni cambio. V-MAIN-000009 y 10, 600 menos 566.40 = 33.60. Regresión de 78 y 80 mm en navegador. Pendiente impresora física. |
| /app/cash | Probado | Con fondo 1000, mixto cierra a 1200, dos turnos con devolución íntegra a 1000. Conteo coincide con esperado. |
| /app/inventory/warehouses | Parcial | SQL, no pantalla. NC-MAIN-000003 vendible devuelve una unidad, stock 17 a 18. NC-MAIN-000004 dañada mantiene 17 tras la venta. No hay almacén de cuarentena. |
| /app/accounting | Parcial | SQL, no pantalla. Ambos asientos 806.40 por lado. Débito por costo 240 en 1200 si vendible, 6000 si dañada. Crédito 5000 en ambos. Costo desconocido y políticas por empresa pendientes. |
| /app/reports | Probado parcialmente | Gerente filtra las tres ventas y NC-MAIN-000004. CSV mixto 566.40, ventas devueltas 0 neto, originales y notas con signos opuestos. Falta reporte separado de deterioro. |

Migraciones 20270112000000 y 20270113000000 en MySQL QA 3329. Cinco pagos anteriores sumaban 3215.50 y quedaron con CashReceived nulo. Tres líneas de devolución previas conservaron su tratamiento vendible. Compilación Release sin errores ni avisos. Playwright 5/5 en money.spec.js y returns.spec.js, 1/1 en reconcile.spec.js. Ver D:/OJunnySyS-QA-5339/proof y D:/OJunnySyS-QA-5339/money. Los identificadores del caso de conciliación son de esta ejecución. Nueva ejecución de cobro genera otros números. No se repitió la suite global.

Estado actualizado de Reclutamiento en la sección siguiente. El disco C quedó sin espacio durante QA. No publicar hasta validar la suite completa y el aislamiento de permisos.

## Revisión del 18 de diciembre · versión por servicio

El inventario de 62 rutas de la base incorpora una fila adicional de RRHH en esta copia. La versión local de caja en 5339 se compiló a las 00:06:10. SHA-256 de OJunnySyS.Web.dll 504c9a8a4c44c41d745e57c7746ea331ee7ace832a5039f96ae6ea9cc20655a5. results-finalmoney terminó a las 00:09:04, results-reconcile a las 00:08:19 y results-reconcile2 a las 00:09:57. Los tres archivos .last-run.json indican passed. El primero de conciliación revisó 6, 7 y NC 2. El segundo cotejó 8, 9, 10 y NC 4. Se comprobó la correspondencia con la base sintética y la evidencia anterior. No se repitieron ventas. La asociación se basa en tiempos, fuentes, identificadores y resultados; los archivos .last-run no contienen firma del binario.

RRHH se ejecuta en 5341, esquema aislado OJunnySyS_HR5341, migración 20270114000000_Recruitment. SHA-256 de OJunnySyS.Web.dll d9efa0ce71edc33fc2548864d866abfec2f1ba3dceda324deeec468042b3c334. Tailwind 4.3.5 y dotnet build src/OJunnySyS.Web -c Release --no-restore -m:2 sin errores ni avisos. Herramientas EF 10.0.14 y runtime 10.0.16. El asistente de preparación temporal tuvo un aviso ASP0000.

- Playwright con hr.config.js y proof/hr.spec.js, 1/1. Gerente móvil crea cargo con una plaza y candidatura, rechaza duplicado y registra entrevista, evaluación humana y oferta. La recarga mantiene el historial. Cajero denegado, segunda empresa sin candidatura ajena. Administración confirma contratación y revisa borrador en escritorio.
- Playwright con proof/plaza.spec.js, 1/1. Caso dependiente del primer candidato sintético. Otra vacante de la misma persona enlaza el mismo borrador. Dos sesiones disputan una plaza para dos personas distintas. Una contratación y una oferta sin contratar, con rechazo visible por falta de plaza. SQL confirmó tres plazas cubiertas, cuatro candidaturas, 19 eventos y dos borradores.
- Decisión de diseño. El correo normalizado identifica el borrador dentro de la empresa y el nombre debe coincidir. Hay una candidatura por vacante y correo. La fecha y el entrevistador son notas libres. La gestión permite al gerente preparar ofertas y la contratación exige además hr.hire. No se activa nómina ni se envían comunicaciones. Sin IA.
- Pendiente. Validación con permisos personalizados y revocación activa, descarte, agenda estructurada, búsqueda y paginación, permisos más finos de lectura de borradores, adjuntos privados, portal público, comunicaciones y reportes. Falta inventario nominal detallado de SJ ERP. Sin pruebas globales de la nueva versión ni integración al checkout Git de C, que continúa sin espacio.
- Playwright proof/menuhr.spec.js, 1/1. Gerencia abrió Recursos humanos desde Módulos en Reportes y llegó al formulario de Reclutamiento. El parche hr-proof/rrhh.patch superó git apply --check en la copia QA sin aplicarse. Incluye fuentes y migración. Recompilar Tailwind al integrar.
Revalidación de lectura en QA 5341. El hash Release coincide con el registrado, sin fuentes C# o Razor posteriores. La migración figura en MySQL. Playwright proof/verify-recruitment.spec.js con hr.config.js, 4/4 en results-verification2 tras corregir el auxiliar de capturas. Administrador y gerente recargan historial completo, cajero denegado, segunda empresa vacía. hr-proof/verification.txt confirma cuatro candidaturas únicas, tres contrataciones, dos borradores, 19 eventos y cero discrepancias de plazas. Se conservaron la base y los resultados previos de duplicados y concurrencia. Sin nuevas ventas ni altas.

## Agenda 5342 · 18 diciembre 2026

D:/OJunnySyS-QA-5339/agenda-5342 contiene el cambio incremental sobre rrhh-5341. La instancia 5342 usa OJunnySyS_HR5342, copia sintética separada con migración 20270115000000_InterviewAgenda. 5341 queda en la versión anterior. Sin alta en nómina, mensajes externos ni decisiones automáticas. Compilación Release 0 errores y avisos. Se dirigieron TEMP, TMP, DOTNET_CLI_HOME, restauración, pruebas y evidencias a D. C reporta 0 bytes disponibles de forma recurrente. Evitar nuevas compilaciones hasta recuperar espacio.

La prueba inicial creó la vacante 4711849 y falló al localizar el selector por etiqueta. Se corrigió el localizador por rol. Playwright con agenda.config.js y proof/resumeagenda.spec.js dio 2/2 al retomar la candidatura creada. El escenario reutilizable es proof/agenda.spec.js. La prueba verificó exclusión del cajero, dos entrevistadores autorizados, rechazo de fecha pasada, bloqueo de realización futura, programación, cambio de fecha y entrevistador, cancelación, recarga, descarte con motivo y filtro por vacante, etapa y período de postulación. Gerente sin borradores. Otra empresa vacía, cajero denegado. MySQL confirmó 3 revisiones, etapa descartada y 2 borradores previos. Tres contrataciones, una oferta y un descarte en los datos de la primera empresa. Ver agenda-proof/sql.txt, agenda390.png y report1366.png.

agenda-proof/agenda.patch es incremental contra rrhh-5341 y excluye artefactos compilados, documentos y pruebas. git apply --check en rrhh-5341 y git apply --reverse --check en agenda-5342 pasaron, sin aplicar. SHA256 6344ffdd2d0b5ee67121deba0cc984276ef0cea1119ce6c6dc4c61b99a455690. Para integrar sobre QA inicial primero corresponde hr-proof/rrhh.patch. Regenerar Tailwind. No se aplicó a Git ni se publicó.

Retoma: tras disponer de espacio, programar cita próxima, esperar a la hora, marcar realizada, registrar evaluación humana y oferta, contratar con administración y verificar idempotencia. La regresión anterior a agenda no certifica esta secuencia nueva. Probar permisos personalizados, concurrencia en cambios de cita y posibles conflictos de horario. Se mantiene C-11 desde unidad fraccionaria y migración hasta devolución e informes, y el inventario nominal pendiente.

## 18 diciembre 2026 · Reclutamiento 5342
Playwright completehire.spec.js con agenda.config.js, 1/1 (37 s). Gerencia realizó entrevista de prueba, evaluó y ofertó sin facultad de contratar. Administración contrató. Recarga y MySQL: vacante 1450426, plaza 1/1, cinco eventos, un borrador vinculado (tres globales). Sin alta en nómina. Evidencias en ../agenda-proof/hire.txt y contratacion-1450426.png desde la raíz de la copia.

## C-11 · 5344 · traslado por almacén
Copia de agenda-5342. MySQL 8.4.3 local 3329, esquema Stock5344 con prefijo OJunnySyS_, clonado de HR5342 (116 migraciones), sin usar C115343. dotnet restore src/OJunnySyS.Web --source $env:NUGET_PACKAGES. dotnet build src/OJunnySyS.Web -c Release --no-restore -m:1 -p:UseSharedCompilation=false (0/0). EF 10.0.16 migración 20270116000000_FractionalTransfers al iniciar, 8 columnas decimal(18,4). Coinciden 16 saldos y 42 movimientos de control, ajustes y traslados antes vacíos. No revertir a int, restaurar copia previa.
Desde directorio padre, REPORT_PROOF apuntando a stock-proof, playwright test stock.spec.js -c stock.config.js --workers=1, ejecutar sobre fixture inicial. Se ejecutaron por separado 2/2 y -g disputan 1/1. Cajero denegado, administración creó C11QA, doble clic 0.8125 de 7, MySQL confirmó 6.1875 + 0.8125, dos movimientos. Dos sesiones intentaron devolver todo, solo RACE44-1 confirmado. Reconexión: MAIN 7 y C11QA 0. Evidencia ../stock-proof. Parche de fuentes transfer.patch contra agenda-5342 verificado con git apply --check y -R --check. Pruebas locales en ../proof/stock.spec.js fuera del parche.
Pendiente reenvío con misma clave, recepción parcial 1.25 con costo InventoryValuation, total de producto y conteo 3.625 con ajuste -0.125 y asiento. Se bloquea delta no entero durante esta fase. Sin aceptación de venta, devolución, reportes ni unidad de medida fraccionaria.

## QA 5345 · recepción y conteo · C-11 parcial
Solo receipt-5345 en D, incremental sobre stock-5344. Sin integrar al checkout principal. MySQL 8.4.3, 127.0.0.1:3329, OJunnySyS_Receipt5345. Copia sintética de Stock5344 más fixture.sql antes de migrar. No ejecutar la fixture de nuevo. EF 10.0.16 con CLI 10.0.14, migración 20270117000000_FractionalReceipts generada y ampliada para ajustes. Cuatro columnas decimal(18,4), conservación de 17 saldos de productos y 2 cantidades recibidas anteriores (ambas cero). Restaurar copia para revertir el esquema. dotnet ef migrations has-pending-model-changes sin diferencias. dotnet build src/OJunnySyS.Web -c Release --no-restore -m:1 -p:UseSharedCompilation=false y recompilación web sin dependencias 0/0.
Prueba desde /app/purchases en órdenes precargadas, no alta de orden. Doble clic, 2.5 x 100 y 1.25 x 120 sin impuestos, costo 106.6667, saldo 3.75, asientos por 250 y 150. Conteo en /app/inventory/adjustments con motivo, saldo 3.625, variación -0.125, débito 6000 y crédito 1200 por 13.33. Primera corrida 2/4 por aviso duplicado y empresa sin almacén, corregidos interfaz y prueba respectivamente. Regresión sobre persistencia 5/5, sin repetir operaciones. Rechazó cinco decimales y exceso. Dos reintentos concurrentes vía API autenticada con misma clave 200, cambio de cantidad 400, sin duplicados. Segunda empresa sin almacén ni ajustes. Cajero denegado en compras. Ancho de documento comprobado a 1366 y 390 para compras.
Evidencia ../receipt-proof/{migration.txt,ef.txt,before-count.txt,verified.txt,regression.log,QA45-A.png,QA45-B.png,count.png}. Desde carpeta padre ejecutar playwright test receipt.spec.js -c receipt.config.js --workers=1 con REPORT_PROOF directorio de evidencias y RECEIPT_QA con ID de orden, línea y clave existente de QA45-B separados por espacios. verify.sql para reconectar. Parche de fuentes receipt.patch validado con git apply --check en stock-5344 y -R --check en receipt-5345, SHA256 7b38ae57bfec116bc26c80c04794a2cab35e2f7b102e614da849923824ce7f60. Pruebas y documentación locales fuera del parche.
Pendientes: unidad de medida y alta inicial, líneas de orden y factura de proveedor fraccionarias, fracciones sin costo, recepción con impuesto y concurrencia inicial, pruebas .NET completas. Siguiente corte: cantidad decimal de venta desde POS hasta costo por línea, reversión vendible/dañada y conciliación de inventario, asientos, reportes y CSV. No se certifican otros módulos.

## 5347 · comprobación integrada
QA local en D, incremento desde agenda-5342, sin tocar el repositorio principal. Se compararon fuentes por SHA256 (../integrated-proof/lineage.txt). El traslado 5344 modificó 18 archivos, 5345 otros 16 cambios incluidos solapamientos y 5346 dos Razor. Los tres ya estaban juntos antes de añadir el prorrateo de devoluciones. La matriz única conserva 63 rutas.
MySQL 8.4.3 en 127.0.0.1:3329, OJunnySyS_Integrated5347. Restauración desde respaldo sintético anterior a 5344. Historial 116 → 117 FractionalTransfers → 118 FractionalReceipts. Conservados 17 productos y dos líneas con recepción en cero. Release sin errores ni avisos. No usar Down sobre saldos decimales. Pruebas desde formularios en la misma base. Playwright 9/9 con proof/integrated.spec.js y proof/selection.spec.js. Copias parametrizadas para reproducción sin claves en tests/IntegratedQA. Verificación posterior en conexión distinta 8/8 con verify.sql. Evidencias en ../integrated-proof/{final-build.log,migration.txt,test.log,verified.txt,allocation.log}.
QA-C11-45: saldo inicial cero. Dos recepciones por 250 y 150, costo promedio 106.6667. Ajuste -0.125 a 3.625 debitó 6000 y acreditó 1200 por 13.33. Traslado de 0.8125 sin pérdida de stock: origen 2.8125, destino 0.8125. Cinco movimientos. Expediente con foco por teclado, filtros, tiempos, escritorio y móvil, cajero denegado y segunda empresa vacía.
POS: ReturnAllocation calcula subtotal e impuesto acumulados sobre importes históricos, con control de escala, exceso y redondeo. Comprobado con dotnet run --project tests/ReturnAllocationChecks -c Release. Falta extender cantidades de contratos y entidades de venta y devolución, valoración sin costo, EF, entradas POS, devolución vendible y dañada, conciliación, informe y CSV. No se ha verificado una venta con fracciones ni ejecutado la suite total. OM009 mantiene separados solicitud y aprobación, responsable, plazos, versionado de etapas y evidencias privadas.
