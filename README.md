# OJunnySyS

OJunnySyS es una plataforma web/PWA para CRM, POS, inventario, compras y operación multiempresa. El producto se desarrolla con **C#, ASP.NET Core .NET 10, Blazor Server interactivo y MySQL** en una arquitectura modular por capas y ejecuta localmente con Laragon.

## Estado actual

- La solución C# incluye landing, autenticación, espacio multiempresa, CRM, oportunidades, tareas, catálogo, inventario, POS, caja, compras y reportes.
- El POS principal está en `/app/pos` y usa la interfaz Blazor WebAssembly con crédito, pagos divididos, descuentos autorizados, ventas en espera, atajos, borradores locales cifrados y recibos. El checkout sigue validándose en línea en el servidor; registrar ventas nuevas sin conexión sigue pendiente.
- Blazor ofrece UI interactiva web y PWA instalable con `manifest`, iconos y pantalla sin conexión.
- La persistencia usa EF Core y MySQL, con migraciones versionadas y capas Domain, Application, Infrastructure y Web.
- El diseñador de documentos está implementado en Blazor; guarda diseños JSON versionados y aislados por empresa, con vista imprimible y datos del catálogo/ventas.
- El catálogo permite cargar imágenes PNG/JPEG/WebP privadas por empresa o usar una URL HTTPS, y asignar las existencias iniciales a un almacén; las terminales mantienen su almacén de venta asignado.
- Los módulos de negocio viven en la solución .NET; no se mantiene una segunda implementación del producto.

## Abrir localmente

En este equipo:

```powershell
.\tools\Start-OjunnyLocal.ps1
```

La aplicación Blazor se sirve en `http://localhost:5144`. El script lee las credenciales locales de `.env` y las pasa al proceso .NET sin versionarlas. La base de datos de Laragon se configura con `MYSQL_PORT`.

Para generar Tailwind, publicar servidor y recursos WebAssembly juntos y ejecutar esa publicación local:

```powershell
.\tools\Start-OjunnyLocal.ps1 -Published
```

Cada ejecución publica en una carpeta nueva dentro de `artifacts/local-preview`, sin reemplazar archivos de una instancia en ejecución. `-Port` permite elegir otro puerto. Esta publicación usa la base y credenciales de `.env`; no prepara ni reinicia una base de pruebas.

Para preparar una actualización sin detener la instancia activa, usa `-Published -PrepareOnly`. El script muestra la carpeta generada. Inicia esa carpeta con `-PublishedPath <carpeta> -Port 5174` para comprobarla; después puedes iniciar la misma carpeta en el puerto habitual tras cerrar la instancia anterior. `PublishedPath` conserva los archivos ya comprobados y evita recompilarlos al cambiar de puerto.

Para iniciar manualmente la aplicación desde la raíz del repositorio:

```powershell
npm ci
npm run css:build
dotnet restore OJunnySyS.slnx
dotnet build OJunnySyS.slnx
dotnet run --project src/OJunnySyS.Web --launch-profile http
```

Durante cambios de interfaz, deja `npm run css:watch` ejecutándose en otra terminal para regenerar Tailwind al guardar componentes Razor. El estándar de diseño está en [`AGENTS.md`](AGENTS.md); la entrada y el tema Tailwind viven en `src/OJunnySyS.Web/Styles/tailwind.css`.

Configura `.env` a partir de `.env.example`; no copies credenciales reales al repositorio.

## Arquitectura objetivo

Lee [`docs/architecture.md`](docs/architecture.md) y [`docs/roadmap.md`](docs/roadmap.md). Domain no depende de frameworks; Application coordina casos de uso y contratos; Infrastructure implementa persistencia MySQL; Blazor presenta los flujos.

`tools/New-OjunnyFeature.ps1` prepara un scaffold inicial de funcionalidad. El generador de clases C# para esquemas MySQL ya está implementado en `tools/OJunnySyS.ClassGenerator`; consulta [`docs/generador-de-clases.md`](docs/generador-de-clases.md) para el preview por capas, los requisitos de conexión de solo lectura y la salida que no sobrescribe archivos existentes.

## Ejecución y garantías

- El objetivo de producto es C#/.NET 10, ASP.NET Core, Blazor y MySQL.
- La PWA almacena solo recursos públicos y shell; jamás almacena páginas autenticadas, respuestas API ni operaciones de venta para replay offline.
- Las funciones aún pendientes se muestran como tales y se documentan en la hoja de ruta.

