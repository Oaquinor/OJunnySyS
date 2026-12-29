# Kardex valorado — especificación de cierre pendiente (sin costos sintéticos)

Base examinada: 6574fe3f14161d485207db41bd2d6f9b7e8ea0fc. `InventoryMovement` en Domain/Purchasing/PurchaseOrder.cs conserva cantidad, saldo, referencia y almacén, pero no importe de valoración ni cantidad costeada. El Kardex por cantidad no prueba valor contable. No reconstruir históricos aplicando el costo actual del producto.

## Cambios de modelo previstos
- Agregar a cada movimiento UnitCostSnapshot (decimal con la precisión del dominio, cuatro decimales), CostedQuantitySnapshot (misma precisión que cantidad), y ValuationAmountSnapshot (dos decimales, magnitud no negativa). Los tres son nullable y se asignan conjuntamente desde el flujo fuente. Cero confirmado no es NULL; valores desconocidos permanecen NULL, incluso después de migrar.
- Una salida conserva cantidad delta negativa y valor absoluto; el signo del movimiento se aplica en el reporte. No mezclar valor estimado, valor contable y costo cero sin evidencia. Validar 0 <= cantidad costeada <= abs(delta), costo no negativo y límites ya admitidos por Product/JournalEntry. Si importe fue redondeado por el flujo fuente, usar ese importe, no recomputarlo en el reporte.
- Registrar identificador estable del documento/operación fuente cuando esté disponible; preferir GUID real a referencia textual. Escritura dentro de la misma transacción que stock, documento, idempotencia y asiento; no agregar un segundo asiento.
- Migración aditiva con columnas NULL sin DEFAULT numérico: existentes no cambian de valor; la API debe distinguir los registros anteriores. Coordinar snapshot EF con otros módulos y comprobar migración desde esquema actual.

## Puntos canónicos identificados
| Operación | Ruta en Infrastructure/Persistence | Captura |
|---|---|---|
| Recepción compra | EfPurchaseOrderRepository.PurchaseOrders.cs | receipt.Quantity y line.UnitCost antes de ApplyPurchaseCost; validar criterio de costo cero/uncosted con dominio y asiento existente. |
| Venta y recetas | EfSalesRepository.Sales.cs | ConsumeAsync llama input.ConsumeInventory(units), retorna InventoryCostSnapshot (UnitCost, UncostedQuantity). Extender stockMovements para retener snapshot por insumo real (no costo promedio del plato). Valor = costo de cantidad costeada con el mismo redondeo vigente del flujo. |
| Devolución de venta no dañada | EfSalesRepository.CustomerReceipts.cs | line.Quantity, line.CostedQuantity y line.UnitCost ya se usan para RestockReturnedInventory; preservar costo de venta original, no precio actual. No crear movimiento de entrada ficticio para devolución dañada/plato preparado. |
| Devolución de proveedor | EfSupplierCreditNoteRepository.cs | product.ConsumeInventory(item.Quantity); el flujo calcula costo × (cantidad - UncostedQuantity) con redondeo de dos decimales. Capturar valor exacto. |
| Ajuste | EfInventoryOperationsRepository.cs | Ajuste ya obtiene unitCost, costedQuantity y valuationAmount y genera asiento ligado a InventoryAdjustment. Capturar esas magnitudes directamente. |
| Transferencia | EfInventoryOperationsRepository.cs | TransferOut/In solo ajustan saldo por almacén. El costo y las unidades sin costo existen a nivel Product, no un lote/stock por almacén. NULL hasta definir asignación canónica, nunca inferir costo individual desde promedio global. |
| Existencia inicial | EfProductCatalogRepository.cs, DatabaseInitializer.cs | No convertir semillas/aperturas a importe contable sin fuente explícita. Mantener NULL cuando evidencia de costo no esté disponible. |

## Reporte
- Mantener Kardex de cantidades intacto. Agregar importe conocido y unidades costeadas con una etiqueta de cobertura: número de movimientos con evidencia / total, cantidad con costo / cantidad movida absoluta, y movimientos no cubiertos. Mostrar NULL como «Sin evidencia» (no cero).
- Totales de importes conocidos por producto/rango, señal clara de incompletitud y exportación CSV con la misma base/filtrado. No afirmar saldo valorizado histórico ni saldo por almacén mientras falten valores de apertura, movimientos o un método de costo asignado por almacén.
- No alterar el costo medio, stock, COGS contable o reglas fiscales como efecto de consultar el reporte. La conciliación con mayor debe utilizar los asientos existentes identificados por documento, no recontabilizar.

## Pruebas mínimas (BD sintética de dos tenants)
1. Migración mantiene movimientos históricos en NULL y cantidades/saldos sin variación.
2. Recepción registra unit cost y valor de la cantidad realmente recibida; reintento idempotente genera un solo movimiento.
3. Venta con cantidades costeadas/parcialmente sin costo; receta con insumos distintos conserva snapshots de cada consumo. Costo total concilia COGS reconocido, no duplica costo del plato.
4. Devolución al costo original aunque costo promedio posterior haya cambiado; cantidades dañadas y platos no reingresables siguen su flujo existente.
5. Ajuste +/- conserva el valor exacto del asiento, incluyendo cero confirmado y cantidad sin costo; devolución proveedor usa costo de consumo real.
6. Transferencias con cobertura desconocida no se presentan como valor cero ni se valorizan doble; apertura sin fuente sigue sin evidencia.
7. Cruce de tenant denegado, filtros y CSV consistentes, cobertura incompleta visible, prueba de regresión de ventas, restaurante, inventario y compras.
8. Prueba de concurrencia y rollback demuestra que snapshot, stock, documento y asiento se confirman o revierten juntos.

Candidato de implementación: las columnas nullable y la captura están incorporadas en los cinco flujos canónicos de la tabla anterior. Los importes del reporte corresponden a evidencia conocida, con entradas/salidas separadas y cobertura del rango completo en cada página. La consulta se lee en una transacción de solo lectura lógica para mantener coherencia entre saldos, totales y página. Los movimientos de fabricación quedan sin valoración en esta iteración: no se introduce una asignación nueva de costos. No se aplica backfill ni migración a producción. Las pruebas focales de dominio y de integración se incorporan; su ejecución debe verificarse en el candidato integrado.
