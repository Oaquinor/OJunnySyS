# Hoja de ruta

## Producto objetivo

OJunnySyS se desarrolla en C#, ASP.NET Core .NET 10, Blazor Server interactivo, EF Core y MySQL. La solución es un monolito modular con Domain, Application, Infrastructure y Web; la misma aplicación entrega la experiencia web y PWA.

- [x] Solución .NET 10 dividida en proyectos Domain, Application, Infrastructure y Web.
- [x] Composición Web por extensiones enfocadas; `Program.cs` se limita al arranque, el pipeline y el mapeo del host. El scaffolder crea listados protegidos y paginados, y documenta permisos explícitos, persistencia tenant-scoped, migraciones y pruebas.
- [x] Persistencia MySQL con EF Core y migraciones versionadas.
- [x] Landing en español con SEO básico, datos estructurados, sitemap y robots.
- [x] PWA instalable con manifest, iconos y página de reconexión.
- [x] Cliente POS dedicado en Blazor WebAssembly, servido por el mismo host y API protegida; permite buscar artículos, seleccionar cliente/vendedor/terminal/medio de pago, confirmar el checkout con precios/impuestos/stock recalculados por el servidor, abrir el recibo y usar atajos F2/F3/F4/F6/F9.
- [x] Inicio local con Laragon y configuración fuera del repositorio.
- [x] Autenticación, roles de plataforma y negocio, bloqueo de acceso y cambio de contraseña inicial.
- [x] Separación de datos y autorización por empresa en CRM, ventas, compras, caja e inventario.
- [x] CRM de clientes, historial de actividad, oportunidades, tareas, etiquetas y segmentos; fichas de cliente con RNC/cédula, dirección de facturación, ciudad, provincia, código postal, notas internas, contactos múltiples/cargo/medios de contacto/principal y cronología tenant-scoped de cotizaciones, ventas, cobros, recibos, devoluciones, oportunidades y actividades; búsqueda por identificación fiscal y migración compatible con registros existentes.
- [x] Catálogo de productos, precios, código de barras y movimientos de inventario; importación CSV con plantilla, vista previa, validación de claves únicas, categorías jerárquicas tenant-scoped y alta/actualización atómica sin modificar existencias ni costos.
- [x] Paginación de productos y agregados globales para los indicadores de catálogo/dashboard; la vista previa del diseñador usa solo filas de muestra y muestra el conteo real del tenant.
- [x] Lecturas paginadas, métricas y valoración del catálogo aisladas detrás de un repositorio y servicio especializados; Productos, compras, solicitudes, cotizaciones, reportes y la ruta paginada de API usan el servicio de catálogo.
- [x] Mapeos EF del catálogo de productos, jerarquía de categorías, impuestos y plantillas de reporte extraídos a `IEntityTypeConfiguration`; el filtro tenant-scoped sigue en `StoreDbContext`.
- [x] Grupos y subgrupos de artículos como catálogo propio por empresa, con selección dependiente, creación inmediata desde el formulario de producto, clave jerárquica única y vínculo tenant seguro; los productos existentes conservan su categoría histórica y se vinculan al catálogo al guardarse.
- [x] POS transaccional, pagos divididos, caja, recibos y ventas a crédito con abonos.
- [x] Historial de ventas paginado en MySQL con búsqueda tenant-scoped por documento, cliente, vendedor y devolución, filtro de estado, enlaces a recibos y resumen de cobros/devoluciones; validado con paginación, búsquedas y aislamiento entre empresas en MySQL, además de un recorrido UI autenticado con POS.
- [x] Descuentos porcentuales por línea autorizados en servidor solo para Administrador/Gerente; los importes e impuestos se calculan sobre el neto, se guardan como snapshot, se reflejan en recibos y se prorratean en devoluciones parciales.
- [x] Devoluciones parciales, reembolsos y notas de crédito con idempotencia, control de cantidades, restock, cartera, caja y reversos contables; integración MySQL de venta con descuento, cambio de tasa, reembolso en efectivo, reverso contable, reposición e idempotencia.
- [x] Reglas de dominio cubiertas por pruebas unitarias de venta a crédito, abonos parciales, límites de saldo, idempotencia y asociación de cobros en efectivo a caja.
- [x] Entradas/retiros manuales de caja con cuentas de contrapartida, clave idempotente y asiento de doble partida; el sobrante/faltante del arqueo se contabiliza atómicamente al cerrar.
- [x] Administración multiempresa de terminales POS con caja por terminal y selección de caja en pagos en efectivo a proveedores.
- [x] Almacenes por empresa, asignación de terminal/compra, saldos por ubicación, transferencias auditables y checkout limitado al stock de la sucursal.
- [x] Ajustes de inventario con aumento, merma y conciliación contra conteo físico autorizados por rol, motivo y usuario inmutables, saldo por almacén, costo promedio/unidades sin costo, idempotencia y asiento balanceado contra cuenta de ingreso/gasto; probado contra MySQL.
- [x] Proveedores, compras, recepciones parciales y completas, cuentas por pagar y antigüedad de saldos.
- [x] Contabilización de cada recepción de compra con inventario, impuesto acreditable y cuentas por pagar; abonos idempotentes reducen la cuenta por pagar y acreditan la cuenta de pago correspondiente.
- [x] Recepciones de compra con clave idempotente por lote, huella de líneas, protección contra reenvíos y vínculo tenant del asiento contable.
- [x] Gastos operativos pagados por caja o banco con proveedor y soporte referenciado, impuesto acreditable, cuenta de gasto, centro de costo, asiento balanceado idempotente; efectivo integrado al arqueo y banco conciliable desde el libro. Verificado: build Release sin advertencias/errores; 71 pruebas de dominio, 15 de aplicación y 17 de integración MySQL aislada aprobadas.
- [ ] Gastos recurrentes, adjuntos digitales de comprobantes, aprobación de gastos y facturas de proveedor aún no pagadas.
- [x] Reportes por empresa y vendedor, con exportación autorizada; detalle de ventas y notas de crédito por numeración, desglose de subtotales/impuestos/cobros/saldos y CSV coherente con filtros. Incluye flujo de efectivo calculado con asientos publicados en cuentas 10xx, saldo inicial/final, entradas/salidas por cuenta y día y CSV dedicado.
- [x] Favoritos personales de reportes persistidos por usuario dentro de cada empresa, con enlaces rápidos a ventas/caja, estados financieros, flujo de efectivo y ventas por centro de costo; prueba MySQL confirma que no se comparten entre usuarios ni tenants.
- [x] Diseñador Blazor de documentos portado desde la maqueta entregada: centro de reportes con búsqueda/favoritos, paleta de componentes/campos, edición de propiedades y orden, deshacer/rehacer, duplicado/bloqueo, vista previa, impresión y exportación CSV; plantillas versionadas por empresa en MySQL conectadas al catálogo y a los indicadores de ventas.
- [x] Estados financieros con comparación del período/corte anterior, análisis vertical por cuenta y vistas gráficas basadas en asientos publicados.
- [x] Administración inicial de tenants, planes, límites y facturación manual.
- [x] Configuración por empresa de zona horaria, moneda y tasa general de impuesto, aplicada en servidor y guardada como snapshot en la venta.
- [x] Catálogo de perfiles de impuesto por empresa, asignación exclusiva por producto y tasa histórica guardada por línea; probado con dos ventas POS MySQL antes y después de cambiar la tasa.
- [x] Cotizaciones multiempresa con precios/impuestos históricos, vigencia, estados y control de revisión; conversión idempotente a venta a crédito conserva los valores ofertados, descuenta inventario y contabiliza cartera en una sola transacción; vista imprimible por empresa con descarga PDF desde el navegador.
- [x] API versionada para los flujos que requieren integración externa.
- [x] Scaffold inicial para funcionalidades y componentes reutilizables.
- [x] Generador de clases C# desde el esquema MySQL con preview y salida por capas sin sobrescribir archivos.
- [x] Recorrido inicial por empresa con checklist basada en datos y panel de estado, prueba, plan y acceso administrador.
- [x] Solicitud y restablecimiento de contraseña mediante tokens de ASP.NET Identity, respuesta que no revela si el correo existe, límites por IP, confirmación previa del email y entrega SMTP reutilizable; enlace local solo en Development si SMTP no está configurado.
- [x] Invitaciones por empresa con enlace de aceptación, creación de contraseña personal, confirmación de correo, control por tenant, reenvío de invitación y enlace local Development; los miembros no confirmados no se ofrecen como responsables en CRM.
- [ ] Verificación extremo a extremo del correo transaccional con SMTP real en el entorno local/producción.
- [x] Auditoría tenant-scoped y append-only de mutaciones de entidades con módulo, pantalla, resultado, correlación y diferencias estructuradas seguras (texto/GUID protegidos); eventos de seguridad para login, bloqueo, logout, confirmación de correo, cambios/restablecimientos de contraseña e invitaciones; historial paginado de descargas CSV de ventas, estados financieros, flujo de efectivo, centros de costo y estados de cuenta, limitado por empresa y sin guardar identificadores ni texto de filtros sensibles. Pendientes: cobertura completa de acciones y lecturas, otras exportaciones y retención.
- [ ] Pasarela de suscripciones con checkout y webhooks firmados e idempotentes.
- [ ] Integración y autorización de comprobantes electrónicos DGII/e-CF. Se añadió una base distinta para administrar rangos de NCF en papel y asignar B01/B02 en ventas y B04 en devoluciones; eso no transmite ni certifica e-CF. Requiere rangos aprobados cargados por cada empresa y validación MySQL antes de habilitarse en producción.
- [x] Configuración de cuentas bancarias y conciliación de estados por CSV contra asientos publicados; control de diferencias, partidas pendientes, aislamiento por empresa e historial cerrado. Falta automatizar conciliación de pagos de tarjetas/transferencias y validar formatos de extracto de bancos locales.
- [ ] Impresión térmica integrada y manejo de conectividad intermitente.
- [x] Paridad operativa del cliente POS WebAssembly para ventas a crédito, vencimiento, pagos divididos, descuentos autorizados en servidor, estacionar/retomar/cancelar ventas, terminal/caja, atajos de teclado y recibo imprimible. Todos los cobros se envían online al mismo caso de uso transaccional del servidor; precios, impuestos e inventario son autoritativos en el servidor.
- [x] Acceso rápido a ajustes funcionales de impresión desde el POS y el recibo; catálogo con carga local segura PNG/JPEG/WebP por empresa o foto HTTP/HTTPS visible en ambas experiencias POS; existencias iniciales asignables a almacenes activos.
- [ ] POS realmente offline: el cliente conserva varios borradores y un catálogo limitado cifrados por empresa/usuario en IndexedDB; exige inscripción revocable de dispositivo ECDSA P-256 para checkout firmado y verifica el contenido canónico del pedido. Si se pierde la respuesta de un cobro ya enviado, al recargar o recuperar conexión reenvía automáticamente el mismo contenido con su clave idempotente; la revocación se serializa con el checkout online. No crea ventas nuevas desconectado. Siguen pendientes una cola durable de órdenes confirmables, conflictos/auditoría de sincronización, arranque frío del shell, impresión offline y pruebas de desconexión/reconexión/concurrencia. Ver ADR 0002.

## Operación y producción

- [x] Flujos autenticados de compra y venta verificados de extremo a extremo sobre MySQL con Playwright y base E2E aislada: proveedor, solicitud, aprobación, orden, recepción, factura, pago; venta POS en efectivo, recibo, devolución/reembolso, nota de crédito y cierre; venta a crédito, cuenta por cobrar y aplicación de cobro por transferencia. También se verifican en MySQL movimientos de caja, idempotencia, cierres con diferencia, conciliación bancaria y aislamiento tenant.
- [ ] Observabilidad, alertas y auditoría operativa completa; se agregaron `/health/live` y `/health/ready` (MySQL) sin filtrar diagnósticos, más límites por IP en registro de empresa, correo, restablecimiento, invitación, login y dispositivos POS. Falta extender límites/auditoría de seguridad, cubrir lecturas y exportaciones, e incorporar métricas y alertas operadas.
- [x] Copias MySQL cifradas y autenticadas, con verificación HMAC antes de restaurar y restauración practicada en esquema desechable aislado.
- [ ] CI/CD integral, despliegue y revisión de seguridad; CI ahora genera un build publicable y SQL MySQL idempotente, con un procedimiento de respaldo/migración/recuperación documentado. Aún falta un hosting/ambiente de producción definido, despliegue automatizado y auditoría de seguridad completa.
- [ ] Términos, privacidad, retención y borrado selectivo de datos por tenant.

No anunciar OJunnySyS como listo para producción hasta cerrar y verificar los pendientes fiscales, operativos, de seguridad y protección de datos para el mercado de despliegue.
