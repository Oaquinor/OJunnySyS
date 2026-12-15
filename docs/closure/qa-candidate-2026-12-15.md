# Evidencia QA del candidato — 2026-12-15

## Entorno y límites

- Equipo: `DESKTOP-CB6G5E3`.
- Copia: `C:\Users\Laptop (Martinez)\.codex\worktrees\ojunnysy\qa-20261215`.
- Rama: `codex/ojunnysy-qa-20261215`; base `f43c4a5eda050ea393edb6842cf4d5095710eca0`.
- Parche recibido: `OJunnySyS_Candidato_QA_20261215.patch`, 305394 bytes, SHA-256 `b4ce348b13addf18a3eed510d6d9747f3d74b7861908c807a76aa29a870cabd2`. `git apply --check` y `git apply` finalizaron correctamente.
- El checkout original no se modificó. No se leyó `.env`, no se usó la instancia MySQL habitual de Laragon (3306), no se ejecutaron operaciones sobre datos reales ni se hizo push o despliegue.
- MySQL temporal: 8.4.3, solo `127.0.0.1:3307`, directorio y esquema separados. Esquemas desechables `OJunnySyS_IntegrationTests` y `OJunnySyS_E2ETests`; datos generados por pruebas. No se copió información personal.

## Versiones

- .NET SDK `10.0.203`.
- Node `v24.16.0`; npm `11.13.0`; Playwright `1.65.1`.
- MySQL `8.4.3`.

## Comandos y resultados

1. `dotnet restore OJunnySyS.slnx` — correcto, auditoría NuGet habilitada; sin advertencias de paquetes vulnerables luego del parche.
2. `dotnet build OJunnySyS.slnx -c Release --no-restore` — correcto, 0 advertencias y 0 errores. Primera compilación detectó `RZ1011` en el parche por usar `section` como identificador Razor; se renombró a `navGroup` y la recompilación pasó.
3. `npm ci` — correcto; auditoría npm informó 0 vulnerabilidades.
4. `npm run css:build` — correcto con Tailwind CSS v4.3.5.
5. `dotnet test OJunnySyS.slnx -c Release --no-build --no-restore --logger 'trx;LogFileName=qa-20261215-final.trx'` con `OJUNNYSYS_TEST_CONNECTION` apuntando a MySQL temporal — **267 aprobados, 1 omitido, 0 fallidos** (137 Domain, 38 Application, 20 Web, 72 MySQL Integration). La omitida es `Optionally_validates_an_operator_supplied_pfx_without_network_or_persistence`; requiere un PFX de operador y no se envió ni cargó certificado.
6. Playwright, base E2E dedicada, `http://127.0.0.1:5313`, flujo consolidado — **12/12 aprobados**. Incluye C-01/02/03/10, límites al cambiar de plan, abono de crédito, compra→aprobación→recepción→factura→pago, menú móvil, resumen, y dos recorridos del diseñador (salida sin fuente y mover/redimensionar/rollo de 58 mm).
7. `git diff --check` — correcto; solo muestra la conversión de fin de línea ya configurada para `tailwind.css` (LF→CRLF).

Las pruebas Playwright escribieron solo en la base temporal. El servidor de prueba no representa un despliegue local persistente ni producción.

## Hallazgos corregidos durante QA

- C-04: salida del diseñador selecciona fuentes permitidas explícitamente; para tipos sin fuente ya no recicla datos de ventas y deshabilita impresión/CSV. La venta admite impresión, mientras CSV se limita a fuentes con exportación definida.
- C-05: arregladas esperas de navegación para cambios entre módulos y grupos plegables. La prueba de período espera la actualización Blazor antes de leer fechas. La prueba del plan deriva el límite desde el catálogo persistido, confirma activación/plan tras recargar y valida que el siguiente producto exceda el límite.
- C-10: búsqueda de producto con existencias por SKU en traslados; búsqueda más allá de los primeros 100, stock cero y aislamiento por almacén se cubren en integración MySQL.
- La compilación detectó y corrigió un identificador Razor inválido antes de la corrida Release final.

## Límites pendientes

- El estado general del cierre sigue abierto. C-06, C-07, C-08, C-09 y C-12 necesitan implementación/revisión o evidencia adicional; C-11 mantiene la limitación explícita de cantidades enteras. No se hizo auditoría visual exhaustiva de las 62 rutas de la matriz ni recorrido de permisos negativos en cada pantalla.
- No se repitió el CI remoto completo ni se generó artefacto publicado.
- Sin autorización de DGII no se afirma certificación fiscal; el PFX opcional no se cargó y no se enviaron documentos fiscales.
- Este registro no autoriza piloto, merge, push ni despliegue.
