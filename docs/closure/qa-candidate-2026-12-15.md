# Evidencia QA del candidato — 2026-12-15

## Entorno y límites

- Equipo: `DESKTOP-CB6G5E3`.
- Copia: `C:\Users\Laptop (Martinez)\.codex\worktrees\ojunnysy\qa-20261215`.
- Rama: `codex/ojunnysy-qa-20261215`; base `f43c4a5eda050ea393edb6842cf4d5095710eca0`.
- Parche recibido: `OJunnySyS_Candidato_QA_20261215.patch`, 305394 bytes, SHA-256 `b4ce348b13addf18a3eed510d6d9747f3d74b7861908c807a76aa29a870cabd2`. `git apply --check` y `git apply` finalizaron correctamente.
- El checkout original no se modificó. No se leyó `.env`, no se usó la instancia MySQL habitual de Laragon (3306), no se ejecutaron operaciones sobre datos reales ni se hizo despliegue. El candidato base `d80a5a5781c69f0d3409fa86c1235345271d5252` se publicó con push normal a `Oaquinor/OJunnySyS:codex/tenant-role-permissions`; el SHA remoto se verificó.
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
- Reportes: la tarjeta de cobros distingue pagos iniciales netos de las ventas a crédito y reembolsos; el gráfico admite valores negativos por notas de crédito. La prueba E2E verifica filtros exportados y columnas de total/cobrado para una venta a crédito.
- POS: navegación de escritorio conserva una fila horizontal y permite desplazamiento en módulos con más opciones; la prueba E2E busca el SKU para no depender del orden acumulado del catálogo.
- E2E: el flujo móvil vuelve a abrir la navegación tras cambiar de módulo; el flujo de cartera verifica el documento de crédito probado en vez de asumir que toda la cartera compartida quedó vacía. La prueba de planes comprueba el valor asignado en la columna persistida.
- La compilación detectó y corrigió un identificador Razor inválido antes de la corrida Release final.

## Límites pendientes

- El estado general del cierre sigue abierto. C-06, C-07, C-08, C-09 y C-12 necesitan implementación/revisión o evidencia adicional; C-11 mantiene la limitación explícita de cantidades enteras. No se hizo auditoría visual exhaustiva de las 62 rutas de la matriz ni recorrido de permisos negativos en cada pantalla.
- El CI remoto del SHA base `d80a5a5` ejecutó CodeQL correctamente, pero el workflow CI falló en 4 de 50 pruebas Playwright (46 pasaron, 1 omitida). Los cambios de esta revisión corrigen tres expectativas/flujos E2E, la vista POS y los reportes; la corrida focalizada y el CI del nuevo SHA se documentan al actualizar este registro.
- Sin autorización de DGII no se afirma certificación fiscal; el PFX opcional no se cargó y no se enviaron documentos fiscales.
- Este push autorizado publica una rama de trabajo para revisión. No se hizo merge, piloto ni despliegue; el cierre global y la auditoría visual/permisos de las 62 rutas siguen abiertos.

## Revalidación antes del siguiente push — 2026-12-15

- Commit base remoto comprobado antes de publicar: `d80a5a5781c69f0d3409fa86c1235345271d5252`; destino `codex/tenant-role-permissions`.
- `dotnet build OJunnySyS.slnx -c Release --no-restore` — correcto, 0 advertencias y 0 errores.
- `npm run css:build` — correcto, Tailwind CSS v4.3.5.
- `dotnet test OJunnySyS.slnx -c Release --no-build --no-restore --logger 'trx;LogFileName=qa-20261215-recheck.trx'` contra MySQL temporal `127.0.0.1:3307` — 267 aprobadas, 1 omitida, 0 fallidas. La única omisión continúa siendo la validación opcional de PFX.
- Playwright focalizado (navegación móvil, liquidación de venta a crédito, catálogo POS, reporte CSV/datos por documento y asignación de plan) — 5/5 aprobadas. `node --check` en ambas pruebas E2E modificadas — correcto.
- `git diff --check` — correcto. MySQL 8.4.3 estuvo aislado en localhost:3307; la instancia normal 3306 y producción no se tocaron.
- En el SHA `edce735950249826c3f1e7089e4ee1d7a7b5d5f0`, `npm run test:e2e` — **50 aprobadas, 1 omitida, 0 fallidas**. La omitida es el flujo SMTP, que se valida en CI con Mailpit.
- GitHub Actions para ese SHA: CI **#133 exitoso** (51 pruebas de navegador aprobadas; .NET 267 aprobadas y 1 omitida por PFX opcional) y CodeQL **#42 exitoso** para C# y JavaScript. Los runs previos fallidos quedaron resueltos: el caso POS ahora espera el elemento dinámico y la prueba de límites usa el número de usuarios existentes al asignar el plan.
- La rama remota se verificó en `edce735950249826c3f1e7089e4ee1d7a7b5d5f0`. Al terminar QA se cerró la instancia temporal `127.0.0.1:3307`; se confirmó que Laragon `127.0.0.1:3306` seguía accesible.

## Lote de autorización para ventas en espera — 2026-12-15

- Base de trabajo QA: `503a4d63ad439fa2106b1ba4b1e2f8eea8e53432` de `codex/tenant-role-permissions`; copia aislada en `C:\Users\Laptop (Martinez)\.codex\worktrees\ojunnysy\qa-20261215`. El checkout original no se tocó.
- `dotnet build OJunnySyS.slnx -c Release --no-restore` — correcto, 0 advertencias y 0 errores.
- `dotnet test OJunnySyS.slnx -c Release --no-build --no-restore` contra MySQL aislado 8.4.3 en `127.0.0.1:3307` — **267 aprobadas, 1 omitida, 0 fallidas** (137 Domain, 38 Application, 20 Web, 72 Integration). La única omitida sigue siendo la validación opcional de PFX. El esquema de integración fue generado por el helper y eliminado al concluir.
- El test MySQL `ProductTaxProfile_IsAppliedByPosAndHistoricalSaleKeepsRateSnapshot` ejercitó la ruta de ventas: selector real de vendedores; operador y vendedor con rol personalizado activo; revocación del rol; usuario no confirmado y usuario de otro tenant como actor y vendedor; usuario sin asignación al terminal; aparcar, reintentar, convertir a venta y rechazar conversión duplicada. También confirma que aparcar no cambia inventario, facturas, asientos ni siguiente NCF.
- `npm run test:e2e -- tests/e2e/navigation.spec.js --grep "venta en espera se retoma en otro terminal"` — **1/1 aprobada**. Una segunda sesión retoma la venta, vuelve a cargar vendedores vigentes, conserva el vendedor válido y cancela la espera.
- `npm run test:e2e -- tests/e2e/navigation.spec.js --grep "POS responde a 320"` — **1/1 aprobada**. Sin overflow horizontal en viewports CSS 320, 390, 683 y 1366 px; foco por Tab de la búsqueda al botón Buscar. 683 px aproxima el ancho CSS disponible con zoom 200 % en 1366; no se cambió el zoom nativo del navegador.
- Capturas reales QA (empresa y productos sintéticos) en `C:\Users\Laptop (Martinez)\AppData\Local\Temp\ojunnysy-qa-evidence-20261215\pos-parked-sales\`: `pos-320px.png`, `pos-390px.png`, `pos-683px.png`, `pos-1366px.png`. No se incluyeron en el repositorio.
- Implementación: guard DB-backed valida usuario actual, tenant, cuenta confirmada/no bloqueada y permiso activo para lectura, aparcado, cancelación y cobro POS. Al convertir una cotización se respeta el permiso `SalesQuotesManage`, para no exigir indebidamente `PosUse` a quien solo tiene permitido convertir cotizaciones. Se reusó `PosSellerAuthorization` en el aparcado y un validador compartido de descuentos, manteniendo la excepción preexistente de administrador/gerente y el permiso `DiscountsApply` de roles personalizados. Al retomar se consulta nuevamente el catálogo de vendedores.
- La matriz existente `/app/pos` quedó actualizada como **Parcial**, con evidencia y límites; no se declara completa la pantalla.
- Siguiente bloqueo comercial: el registro aparcado no guarda lista/tarifa de precio ni tipo NCF. El modo crédito se bloquea en la interfaz al aparcar, pero el payload persistido no representa la intención comercial completa; hay que modelarla, versionarla, revalidarla y resolver el comportamiento entre terminales antes de cerrar esa ruta. Los descuentos y el vendedor sí se guardan; el vendedor se vuelve a validar. El flujo multi-terminal validó retomar/cancelar, no el cobro concurrente desde dos terminales.
- No se usó la base 3306 ni el `.env`; no hubo cambios en el checkout original, producción ni despliegue. El push de este lote se registrará con el SHA remoto y estado de CI en cuanto concluya.

## Reanudación local — intención comercial POS — 2026-12-17

- Equipo `DESKTOP-CB6G5E3`; QA `C:\Users\Laptop (Martinez)\.codex\worktrees\ojunnysy\qa-20261215`; rama `codex/ojunnysy-qa-20261215`, base `d0c2a06d2ae9c24887b73ebb13993013487444ea`. Los cambios de esta fase permanecen locales y sin commit. El checkout original se mantuvo en `f43c4a5eda050ea393edb6842cf4d5095710eca0` y no se tocó.
- Release: `dotnet build OJunnySyS.slnx -c Release --no-restore` — correcto, 0 advertencias, 0 errores. `dotnet ef migrations has-pending-model-changes --project src/OJunnySyS.Infrastructure --startup-project src/OJunnySyS.Web` — correcto, sin cambios pendientes del modelo. La base E2E aplicó la migración `20270111000000_ParkedSaleCommercialIntent` en su esquema temporal.
- MySQL temporal 8.4.3 escuchó en `127.0.0.1:3307`. `dotnet test OJunnySyS.slnx -c Release --no-build --logger 'trx;LogFileName=qa-full-dotnet-20261217-final.trx'` con `OJUNNYSYS_TEST_CONNECTION` restringida al esquema de integración temporal — **267 aprobadas, 1 omitida, 0 fallidas**: 137 Domain, 38 Application, 20 Web y 72 Integration. La única omitida requiere un PFX suministrado por un operador; no se cargó certificado ni se llamó a DGII.
- `npm run test:e2e -- tests/e2e/navigation.spec.js tests/e2e/pos-offline-drafts.spec.js` — **50/50 aprobadas** (48 navegación y 2 borradores POS), incluidos cobro/cierre de caja, reanudación entre terminales, venta a crédito con cliente/vencimiento/lista/NCF, validación de cambios, compras, cartera, reportes CSV, CRM, permisos y diseño responsive. La ejecución tomó 7.2 minutos.
- Tras esa suite se añadió una comprobación UI de cierre seguro cuando el tipo general del medio guardado dejó de estar activo; la compilación Release posterior pasó. No se simuló la desactivación del medio en Playwright, por lo que ese camino de error queda sin prueba UI focal.
- En el recorrido de dos terminales, el medio de pago Card se seleccionó al aparcar y volvió seleccionado al reanudar; el caso crédito retuvo cliente, vencimiento, lista y B02. La comprobación de backend compara exactamente el enum de intención guardado con el del checkout. Las ventas viejas sin esquema comercial requieren edición y revisión expresa. Aparcar no cobra ni emite NCF, asiento ni salida de inventario; la conversión revalida precio, impuesto, revisión de lista y stock en servidor.
- Alcance funcional aún parcial: el modelo guarda el tipo general del medio (efectivo/tarjeta/transferencia/otro), no el ID del instrumento ni el reparto/importes de medios múltiples. Por eso se deshabilita “En espera” cuando hay más de un medio, con una indicación visible. Los permisos negativos y la revisión visual exhaustiva de las 62 rutas no forman parte de esta revalidación; las demás filas abiertas de la matriz continúan abiertas.
- `dotnet test OJunnySyS.slnx -c Release --no-build --logger 'trx;LogFileName=qa-full-dotnet-20261217-verified.trx'` — resultado final repetido después del último cambio: **267 aprobadas, 1 omitida, 0 fallidas**. Los TRX están bajo `tests/*/TestResults/` en la copia QA.
- El proceso temporal MySQL iniciado para esta QA se detuvo al terminar. `127.0.0.1:3307` quedó sin listener; `0.0.0.0:3306` conservó su listener previo (PID 18132). No se usó `.env`, no se tocó la base habitual, no se hizo push, deploy ni cambio en producción.
