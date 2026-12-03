# Revisión del flujo de aprobación de gastos — 2026-12-03

## Cambios

- Las personas con `expenses.manage` pueden enviar una solicitud con fecha, proveedor, comprobante, perfil de impuesto, cuenta contable, centro de costo y justificación.
- `expenses.approve` controla las decisiones. La persona solicitante no puede aprobar ni rechazar su propia solicitud; el rechazo exige nota y las decisiones usan revisión optimista.
- Aprobar no crea un gasto, pago, movimiento de caja ni asiento. El pago se inicia desde una solicitud aprobada; el servidor compara los campos aprobados con los datos vigentes y registra gasto, asiento y resolución pagada en una transacción. El índice único impide asociar una solicitud a más de un gasto.
- Las solicitudes y decisiones quedan dentro del tenant activo. Las migraciones se ordenaron después del historial existente de diciembre.

## Validación

- `dotnet build src/OJunnySyS.Web/OJunnySyS.Web.csproj --no-restore`: correcto, 0 advertencias, 0 errores.
- Solución completa: `dotnet test OJunnySyS.slnx --no-restore`, 142/142 (92 Domain, 18 Application, 32 MySQL Integration).
- Pruebas de dominio de aprobación: 3/3 correctas.
- Prueba MySQL aislada `Approved_expense_is_paid_once_and_updates_approval_with_balanced_entry`: correcta. Usa un esquema temporal del harness y comprueba que aprobar no contabiliza, el pago es idempotente y el estado pasa a pagado junto al asiento.
- `dotnet ef migrations has-pending-model-changes`: sin cambios pendientes.
- La primera ejecución completa del assembly de infraestructura reveló que la migración `ElectronicCreditNotes` intentaba eliminar un índice todavía usado por la FK de venta. Se corrigió para retirar y restaurar la clave foránea alrededor del cambio de índice. Después, el assembly completo pasó desde una base temporal vacía (32/32), incluida la nueva prueba del flujo aprobado.

## Pendiente

Adjuntar y descargar comprobantes digitales de gastos con el mismo control tenant-scoped y almacenamiento separado aplicado a las facturas de proveedores. Las pruebas usaron esquemas temporales; la migración no se aplicó a la base de desarrollo.
