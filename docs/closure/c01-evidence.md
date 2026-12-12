# C-01 — Nota de crédito y reembolso en estado de cuenta

Decisión: estado comercial bruto; nota y reembolso son movimientos separados. No altera cobros, devoluciones, asientos ni existencias ya registrados. Corrige la proyección y sus salidas.

## Regresión antes/después

- `CustomerStatementRefundIntegrationTests.Statement_OffsetsRefundsInPeriodAndOpeningBalanceWithoutCrossingTenants`: antes, fallo esperado **0 frente a -100.00** en `ClosingBalance` (ejecución 1 fallida, ninguna omitida).
- Después: prueba aprobada con factura pagada 100 y devolución/reembolso 100; factura 100, cobro 60, nota 70 y reembolso 30; nota en mes posterior al pago; saldo de apertura del mes siguiente; empresa ajena con factura de 999 que no aparece en la consulta.
- `ProductTaxProfile_IsAppliedByPosAndHistoricalSaleKeepsRateSnapshot`: aprobada ampliando el flujo real con un cliente. Venta y cobro 99, nota y reembolso 99: saldo 0. Conserva las comprobaciones existentes de stock, costo, impuesto histórico, caja, idempotencia y asientos balanceados.
- Ejecución combinada MySQL: **2 aprobadas, 0 fallidas, 0 omitidas**. Verificación adicional de la variante de aislamiento con factura ajena: **1 aprobada**.
- Aplicación: **38 aprobadas, 0 fallidas, 0 omitidas**, incluyendo separación de ventas, cobros, notas, reembolsos y totales brutos.

## Navegador y CSV

Caso `C-01 estado de cuenta y CSV compensan una devolución reembolsada`: **1 aprobado**. Se crea un cliente/producto/terminal ficticios, se emite factura a crédito de 100, se cobra por transferencia y se reembolsa la devolución completa. La API, el CSV y la pantalla muestran ventas 100, cobros 100, notas 100, reembolsos 100 y saldo 0.

La primera ejecución del navegador se detuvo en una expectativa de CSV sin comillas; el archivo ya contenía saldo correcto. Se corrigió la expectativa al formato escapado real, manteniendo la misma validación de 0.00. El recorrido completo pasó después; no se retiró ninguna comprobación financiera.

Capturas locales inspeccionadas:

- `artifacts/closure/c01/statement-desktop.png` — viewport 1366×768, captura completa.
- `artifacts/closure/c01/statement-mobile.png` — viewport 390×844, captura completa; sin desborde horizontal del documento, tabla desplazable dentro de su contenedor.

QA usa exclusivamente `OJunnySyS_ClosureC01_Test` y puerto 5312. Las pruebas MySQL de .NET usan esquemas temporales aleatorios creados por la fixture. No se tocaron datos del usuario ni se hicieron pagos, envíos fiscales o despliegues.

## Comandos reproducibles

Con `OJUNNYSYS_TEST_CONNECTION` apuntando a una instancia MySQL local de pruebas:

```powershell
dotnet test tests/OJunnySyS.Infrastructure.IntegrationTests/OJunnySyS.Infrastructure.IntegrationTests.csproj -c Release --no-restore --filter 'FullyQualifiedName~CustomerStatementRefundIntegrationTests|FullyQualifiedName~ProductTaxProfile_IsAppliedByPos'
dotnet test tests/OJunnySyS.Application.Tests/OJunnySyS.Application.Tests.csproj -c Release --no-build --no-restore
```

Tras preparar y arrancar el servidor QA aislado, verificar `/health/ready` antes de ejecutar:

```powershell
$env:OJUNNYSYS_E2E_BASE_URL='http://127.0.0.1:5312'
$env:OJUNNYSYS_E2E_REUSE_SERVER='1'
npx playwright test tests/e2e/navigation.spec.js --grep 'C-01 estado de cuenta'
```

La evidencia corresponde al árbol de trabajo con los cambios previos de precios manuales preservados; no es un artefacto de release ni cierra los demás IDs del mandato.
