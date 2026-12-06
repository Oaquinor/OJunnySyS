# Arquitectura de OJunnySyS

## Estilo

Monolito modular con capas limpias. CRM, catálogo, ventas y POS son áreas del mismo producto y despliegue. Se mantienen límites de módulo en Domain y Application antes de separar servicios: no se distribuyen transacciones de venta entre procesos.

    Browser
      └─ OJunnySyS.Web (marketing, Blazor Server, POS WebAssembly alojado + API /api/v1)
           ├─ OJunnySyS.PosClient (cliente POS WebAssembly)
           └─ OJunnySyS.UI (componentes Razor compartidos con el cliente POS)
           └─ OJunnySyS.Application (casos de uso y puertos)
                └─ OJunnySyS.Domain (reglas, entidades y estados)
           └─ OJunnySyS.Infrastructure (EF Core, MySQL, integraciones)

Dependencias permitidas: Web → Application, Infrastructure, PosClient y UI; PosClient → Application y UI; UI → ninguna capa de negocio; Infrastructure → Application y Domain; Application → Domain; Domain → ninguna capa externa. Los componentes Razor solo llaman a servicios de aplicación. Infrastructure crea un DbContext por operación mediante IDbContextFactory; así un circuito Blazor no conserva un contexto de larga vida. UI comparte controles visuales sin hacer que la aplicación Web dependa del ensamblado ejecutable WebAssembly.

## Módulos y responsabilidades

- **Composición Web**: `Program.cs` queda como punto de composición del host. Presentación, rate limiting, Identity, autorización y servicios se registran con extensiones en `Web/DependencyInjection`; el pipeline HTTP vive en `WebApplicationExtensions`; los contratos de solicitud/respuesta residen junto a endpoints. El scaffolder genera una lista autenticada con estados de carga/error/vacío y paginación, y su guía exige completar permisos, persistencia tenant-scoped y pruebas antes de habilitar el módulo.
- **Navegación por módulos**: `Web/Navigation/ModuleNavigationCatalog` es la fuente única de tarjetas de módulo, enlaces laterales, agrupación de rutas, permisos de navegación y ruta de entrada disponible para el usuario. Solo muestra módulos con al menos una pantalla accesible y selecciona una entrada que coincide con sus claims/roles. Esto mejora la navegación, pero no sustituye la autorización de cada página o endpoint: sus políticas siguen siendo obligatorias y autoritativas.
- **Catálogo de productos**: `IProductCatalogRepository`/`EfProductCatalogRepository` administra consultas paginadas, búsquedas por almacén, altas, edición, estado, indicadores y valoración. `ProductCatalogService` centraliza mapeo, límites de paginación y contratos para mantenimiento, POS, inventario, compras y cotizaciones.
- **Operaciones de inventario**: `IInventoryOperationsRepository`/`EfInventoryOperationsRepository` centraliza ajustes, conteos físicos y traslados. Mantiene en transacciones únicas la actualización de existencias, el historial de movimientos y los asientos de valoración; las pantallas y endpoints usan `InventoryOperationsService`.
- **Cuentas por cobrar**: `IReceivablesRepository`/`EfReceivablesRepository` calcula el envejecimiento desde ventas completadas, abonos y devoluciones en una lectura consistente; `ReceivablesService` centraliza fecha de corte, paginación y presentación del reporte. El registro de cobros sigue coordinado con ventas, caja y contabilidad.
- **Cuentas por pagar**: `IPayablesRepository`/`EfPayablesRepository` calcula saldos después de pagos, notas de crédito y aplicaciones de anticipos, además de la mercancía recibida pendiente de factura; `PayablesService` aplica fecha de corte y presentación por antigüedad. Los pagos y aplicaciones se mantienen en sus transacciones de compras.
- **Clientes**: `ICustomerRepository`/`EfCustomerRepository` concentra búsqueda, paginación, mantenimiento, ficha, ventas asociadas y estado de cuenta. `CustomerService` aplica reglas del caso de uso y mapea contratos; CRM y POS usan búsquedas compactas, mientras directorio/cotizaciones paginan en servidor. Así se evita que el repositorio comercial central retenga el mantenimiento de clientes.
- **Proveedores**: `ISupplierRepository`/`EfSupplierRepository` y `SupplierService` son responsables del directorio, estados, revisión optimista, conteos y búsquedas paginadas. Las órdenes, solicitudes y anticipos consultan el catálogo de proveedores activos desde el mismo caso de uso; las operaciones de compras permanecen en su límite transaccional.
- **Atributos personalizados**: `CustomFieldService` valida los tipos/textos y `ICustomFieldRepository` persiste definiciones y valores con filtro tenant-scoped, unicidad por sección/código/registro, revisión optimista y opciones enumeradas. `CustomFieldsEditor` comparte la presentación y captura en clientes, productos y proveedores. La configuración requiere `company.manage`; completar valores sigue usando los permisos del módulo de cada registro. Los campos se desactivan sin borrar sus valores históricos.

- **CRM**: perfil y contacto de clientes; ficha con cronología de ventas, oportunidades, actividades y tareas; oportunidades con etapas, valor, fecha esperada y responsable; actividades y tareas asociadas al cliente con vencimiento, asignación y cierre. Los responsables se validan como miembros activos del mismo tenant. Las oportunidades y actividades quedan aisladas por tenant y están expuestas como casos de uso, API versionada e interfaz.
- Los cambios de datos de cliente usan `Revision` como token de concurrencia optimista; la desactivación es lógica para preservar ventas y actividades históricas.
- **Catálogo**: SKU/código de barras, precio, grupo y subgrupo tenant-scoped con referencia explícita, estado, foto por URL HTTP/HTTPS o carga PNG/JPEG/WebP privada por empresa y existencias por almacén. El selector permite crear grupos y subgrupos sin salir del alta; los valores históricos de categoría se mantienen y se vinculan al catálogo cuando el producto se guarda. Las fotos cargadas se sirven por una ruta autorizada con `private, no-store`; el service worker excluye `/media/`. El alta permite enviar el saldo inicial a una ubicación activa; el traslado entre ubicaciones conserva trazabilidad.
- **Diseñador de documentos**: plantillas JSON por empresa, versionadas para evitar sobrescrituras; lienzo imprimible con campos de empresa, tabla real de productos e indicadores recientes de ventas. La pantalla está implementada en Blazor con el diseño del ZIP como referencia visual, y persiste mediante Application/Infrastructure en MySQL.
- **Ventas/POS**: carrito, cliente opcional, pago, líneas y total; una transacción valida existencias, registra la venta, descuenta inventario y escribe el movimiento correspondiente. Las ventas a crédito requieren un cliente y vencimiento, no dependen de un turno abierto y reconocen cuentas por cobrar sin registrarse como efectivo. Los abonos son recibos inmutables e idempotentes; generan el asiento débito de caja/banco y crédito de cuentas por cobrar. Solo los abonos en efectivo mueven el arqueo. Toda operación conserva el código de terminal.
- `/app/pos/client` es el cliente POS dedicado en Blazor WebAssembly alojado y usa la misma sesión/API same-origin: crédito, pagos divididos, descuentos autorizados, ventas en espera, atajos y recibos. Al confirmar una venta la API vuelve a validar permisos, precios, impuestos, stock, caja y pagos. Los borradores se cifran individualmente con AES-GCM en IndexedDB, con clave por empresa/usuario/orden; hasta 100 productos del almacén también pueden conservarse cifrados. Clientes, crédito, pagos y ventas confirmadas no se guardan offline. La interfaz no emite recibos ni altera caja desconectada. El arranque frío, una cola explícita de checkouts sincronizables y la resolución de conflictos siguen fuera de la primera fase.
- **Terminales POS**: códigos permanentes por tenant, nombres editables, activación con revisión optimista y aislamiento de caja por terminal. No se puede desactivar una terminal con turno abierto ni desactivar la última terminal activa.
- **Inventario por almacén**: saldos por producto y ubicación con balance agregado en el catálogo; cada terminal asigna un almacén y ventas/recepciones actualizan saldo local, total de producto y ledger en una transacción. Los traslados escriben salida y entrada vinculadas por referencia.
- **Indicadores de catálogo**: los conteos del dashboard y el diseñador consultan agregados globales del tenant; no deducen el total de productos o clientes de una lista de búsqueda limitada. Las filas de muestra del diseñador se leen con paginación.
- **Caja**: un turno abierto por terminal; operaciones bloquean las filas de tenant/sesión para coordinar ventas, entradas/retiros, pagos en efectivo a proveedores y cierre con arqueo. Cada movimiento queda ligado al turno y terminal.
- **Compras**: proveedores por tenant, órdenes con costos capturados como snapshot y almacén de recepción, recepciones parciales y completas, e incrementos de inventario transaccionales. Cada movimiento conserva almacén, cantidad, balance posterior, tipo y referencia.
- El directorio de proveedores tiene ruta propia y separa su mantenimiento de las órdenes. La consulta pagina en servidor, muestra conteos globales del tenant y permite buscar, editar, desactivar y reactivar; la actualización de estado valida `Revision`. La pantalla de órdenes usa únicamente proveedores activos, permite filtrar y recorrer el catálogo sin el límite anterior de 100 opciones y enlaza al directorio.
- Proveedores usan revisión optimista en edición/baja; cancelar órdenes bloquea la fila de compra y solo es válido antes de cualquier recepción o pago. Los abonos se guardan en un ledger inmutable por tenant y los pagos en efectivo se coordinan con el turno de caja en la misma transacción.
- La antigüedad de saldos se calcula por fecha de vencimiento y fecha de negocio de la empresa, no por la zona horaria del servidor.
- **Recibos**: vista imprimible derivada de la venta persistida, protegida por tenant; no acepta precios enviados por el navegador.
- **Plataforma**: empresa, usuarios, roles y ciclo de prueba. Las invitaciones se crean pendientes de confirmación, usan un token de Identity para que la persona cree su contraseña, y se consultan/reenvían solo dentro del tenant invitante. Los miembros sin correo confirmado se excluyen de asignaciones CRM y del conteo de accesos habilitados. Una compuerta central revisa estado del tenant y del usuario en rutas web/API; los repositorios repiten la validación en cada operación para cubrir circuitos Blazor persistentes.
- **Auditoría inicial**: `StoreDbContext` agrega, en la misma transacción, eventos append-only para altas/cambios/eliminaciones de entidades tenant-scoped y cambios del tenant. Registra actor, tipo/ID de entidad, acción, módulo, ruta cuando está disponible, resultado, nombres de campos, valores estructurados permitidos y traza. Los valores de texto e identificadores GUID se protegen; si el detalle estructurado excede el límite se omite completo. `AccountSecurityAuditor` registra eventos controlados de login, bloqueo, logout, restablecimiento/cambio de contraseña y aceptación de invitación sin credenciales, correo, IP ni tokens. La consulta pagina dentro del tenant, exige `audit.read` y muestra cambios protegidos. Aún faltan bitácora de lecturas, todas las acciones administrativas, retención/exportación y operación completa; no declarar el requisito de auditoría cerrado.
- Configuración fiscal, métricas/alertas y controles operativos siguen pendientes antes de producción.
- Los cambios de permisos/roles y la desactivación de usuarios rotan el sello de seguridad de las cuentas afectadas. Los tickets de autenticación y los circuitos Blazor revalidan ese sello cada minuto para revocar accesos que quedaron abiertos.
- El contexto de empresa se sincroniza al abrir o reconectar un circuito Blazor. El layout bloquea las páginas `/app` si el principal no contiene un `tenant_id` válido y dirige a PlatformAdministrator al panel de empresas; así la navegación interna presenta un estado accionable en vez de inicializar servicios tenant-scoped sin contexto.
- **Alta de empresas**: el registro confirma correo, crea tenant aislado e inicializa almacén y terminal; el panel «Mi empresa» muestra estado del espacio, plan/prueba, cuenta administradora y checklist basada en productos, clientes, identidad comercial y ventas reales. El detalle del flujo y sus límites actuales está en `docs/alta-y-espacio-de-empresa.md`.

## Persistencia

MySQL 8 es el motor previsto. StoreDbContext configura índices únicos, precisión decimal y relaciones explícitas. Los cambios de esquema se conservan en Infrastructure/Persistence/Migrations. Configura la conexión con ConnectionStrings__OjunnySyS; no guardes credenciales reales en el código.

Las configuraciones de `Product`, `ProductCategory`, `TaxProfile` y `ReportTemplate` usan clases `IEntityTypeConfiguration` descubiertas desde el assembly de Infrastructure. Los filtros globales de empresa para estas entidades continúan definidos por `StoreDbContext`, donde pueden usar el tenant activo por contexto.

Para una venta, el repositorio bloquea los productos y cliente necesarios, valida existencias, crea Sale/SaleLine, ajusta StockOnHand y registra InventoryMovement en la misma transacción. Para recepción, bloquea orden y productos, valida la cantidad pendiente, actualiza el estado por línea y registra stock y movimiento en una sola transacción. Si falla una regla o escritura, nada de la operación se confirma. El cierre de caja y el checkout se serializan bloqueando la fila de sesión, de modo que el arqueo incluye todas las ventas confirmadas antes del cierre.

## Convenciones

- C# nullable habilitado; advertencias de compilación bloquean la integración.
- Nombres de tipos y miembros en inglés, texto visible en español.
- UTC al almacenar; la zona horaria del negocio se configura explícitamente para períodos y fechas de pantalla.
- Tipos de entrada separados de entidades persistidas; no enlazar JSON público directamente a entidades.
- Operaciones asíncronas aceptan CancellationToken.
- Errores esperados de dominio se presentan como validaciones; no exponer detalles internos al navegador.
- Los nuevos procesos comienzan como casos de uso en Application y reglas/invariantes en Domain.

## Componentes transversales necesarios

Autenticación, autorización por empresa/rol, auditoría, idempotencia de checkout, observabilidad, límites de API, copias de seguridad y estrategia de despliegue son requisitos para producción; están en roadmap.md.

## Caja y recibos

Cada terminal admite como máximo un turno abierto. La apertura, cada entrada/retiro, checkout, pago en efectivo a proveedor y cierre trabajan dentro de transacciones MySQL y bloquean las filas de tenant/sesión que serializan operaciones concurrentes. El efectivo esperado se calcula como fondo inicial + ventas completadas en efectivo + entradas − retiros; tarjetas/transferencias no afectan el efectivo del cajón. El cierre conserva valor esperado, conteo y diferencia, además de quién abrió/cerró.

Cada venta queda asociada al turno y al usuario autenticado. El recibo consulta el snapshot de líneas, impuestos y total guardado; sus preferencias por empresa incluyen diseño clásico/minimalista/detallado, papel térmico/A4, tipografía, tamaño, márgenes, densidad y visibilidad de datos. Estas preferencias afectan solo la representación impresa, nunca los importes históricos. La operación guarda los cambios junto a la configuración fiscal/empresarial mediante la capa de aplicación y una migración versionada.
# Estado de arquitectura

Esta es la arquitectura objetivo de OJunnySyS: ASP.NET Core .NET 10, Blazor Server interactivo y MySQL mediante EF Core. La interfaz Blazor usa la misma aplicación C# para renderizar flujos web y PWA instalables.

