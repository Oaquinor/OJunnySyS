# Contrato de integración: registro de pago íntegro de nómina

Estado: diseño de implementación, **no disponible todavía**. El candidato de devengo PR #16 (1bedc77c70f8a66b7452fe3db3158319149f5b5f) no se modifica. No ejecuta transferencias, no calcula ISR/TSS, no acredita desembolso.

## Alcance acotado

- Registrar un desembolso ya efectuado y comprobado por el usuario. Un empleado, un período contabilizado, importe neto íntegro. No anticipos, cuotas, parcialidades, procesos bancarios ni tasas inventadas.
- Seleccionar una cuenta bancaria activa del tenant o, para efectivo en caja operativa, un medio efectivo y turno abierto al que el operador esté autorizado. Referencia del desembolso obligatoria (máximo 120 caracteres); fecha de operación explícita no futura y no anterior a devengo.
- Separar permisos `payroll.manage` y `payroll.post` de `payroll.pay` y `payroll.payment.reverse`; todos los accesos se verifican en servidor. No otorgar a Manager implícitamente por incluir nuevos permisos en All. Actualizar configuración de roles y políticas de autorización y probar roles personalizados.
- No asociar `SupplierPayment`: su relación y pasivo nacen de compras/facturas del proveedor.

## Contratos y datos

- `PayrollPayment`: TenantId, Id, PayrollAccrualId, snapshot EmployeeId/StartsOn/EndsOn, SourceJournalId y SourceLiabilityAccountId, Amount, PaidOn, DestinationLedgerAccountId, DestinationKind, BankAccountId o CashSessionId/CashPaymentMethodId, Reference, RecordedByUserId, PaymentJournalId, IdempotencyKey, createdUtc; estado activo/revertido calculado sobre los datos persistidos, no sobre cambios en la interfaz.
- `PayrollPaymentReversal`: TenantId, Id, PayrollPaymentId, motivo obligatorio, ReversalOn, RecordedByUserId, ReversalJournalId, IdempotencyKey. Solo una reversión por pago; no borrar documentos. Reapertura de saldo calculada tras asiento compensatorio confirmado.
- `IPayrollRepository`: LoadAsync devuelve estado/saldo y destinos permitidos; RecordPaymentAsync(periodId, date, destinationId, reference, idempotencyKey); ReversePaymentAsync(paymentId, date, reason, idempotencyKey). El cliente jamás envía importe ni cuenta de pasivo. DTO devuelve documento/fecha/referencia/journal y estado real.
- Migración dedicada con clave compuesta tenant/id para vinculaciones, índice único tenant/idempotencyKey, y mecanismo único para impedir dos pagos activos del mismo devengo. La transacción bloquea fila de devengo, valida y genera asiento y documento juntos; índice único protege simultaneidad y rutas alternativas. Reintentar la misma clave con idéntico payload devuelve el resultado existente; diferente payload se rechaza. Alinear identificador de migración y snapshot con las otras extensiones del ERP y revisar SQL idempotente y actualización sobre datos existentes.

## Contabilidad y consistencia

`EfPayrollRepository.AdvanceAsync` actualmente reconoce bruto en 6100, neto acreedor en 2400 y deducciones acreedoras en 2410. El pago toma del asiento fuente tipo PAYROLL, SourceId igual al devengo, JournalId igual al registrado, tenant igual, y línea acreedora original de pasivo neto. Valida concordancia entre el importe de esa línea y neto del devengo, sin tocar 2410. No obtiene el pasivo de una cuenta elegida por el operador.

Banco: débito al pasivo del asiento fuente y crédito a la cuenta contable activa vinculada a BankAccount. Validar moneda del tenant, elegibilidad y registrar referencia en el asiento. Usar flujo de conciliación existente de partidas de libro, sin simular extractos o confirmación bancaria.

Caja operativa: no basta con una cuenta contable 10xx. `EfCashSessionRepository` calcula arqueo con CashMovements y otros tipos explícitos; asiento aislado dejaría la caja descuadrada. Reutilizar una operación de caja transaccional interna, no invocar RecordCashMovementAsync en una segunda transacción. Guardar una sola salida por pago, referenciar el movimiento y producir **un solo asiento** para la misma operación. Si no se puede reconciliar el turno y su eventual corrección sin crear movimientos de efectivo inexistentes, no exponer ese destino como disponible. No fingir devolución de efectivo en una reversión administrativa.

Reversión: compensación contable de asiento de pago original, motivo y permiso, cuentas e importe del asiento original, fecha operativa válida. No ejecuta devolución ni transfiere dinero. Para caja física se requiere coordinar con la política de corrección de arqueo: separar corrección de registro original inexistente de una devolución física real, y no crear entrada de efectivo ficticia. Si la salida ya ocurrió, una reversión puramente contable no debe cambiar caja como si se hubiera devuelto dinero; no habilitar esa opción hasta resolver su mecanismo coherente con cierre de caja.

`StoreDbContext.SaveChangesAsync` ya bloquea tenant y valida fechas de asientos contra períodos cerrados. Mantener ese guard en misma transacción para pago y reversión. Pruebas de concurrencia deben contemplar cambio de estado/cierre contable simultáneo.

## Interfaz y pruebas de aceptación

- En Nómina, fila Contabilizada: importe neto por pagar, estado Pendiente; botón Registrar pago solo para rol autorizado. Formulario exige fecha, destino válido, referencia, confirmación explícita de desembolso ya realizado; no usa lenguaje de ejecutar transferencia. Visualización y recibo muestran evidencia registrada y asiento de pago únicamente si la transacción persistió.
- Recibo de devengo permanece inequívoco: no acredita pago. Documento de pago diferenciado, estados pagado/revertido con vínculo al asiento y referencia, sin falsa verificación bancaria. Reversión pide motivo y muestra efecto sin afirmar reembolso.
- Pruebas de dominio: importe fuente, actor y tenant; rechazar no contabilizado, fecha, referencia, cuentas inactivas, permisos, repetición distinta, intento de parcial; saldo pendiente, pagado y revertido.
- Integración MySQL sintética: migrar y crear devengo de bruto 1,035, deducciones 25, neto 1,010; pago balanceado 1,010, sin variar 2410; una sola fila/asiento con dos peticiones concurrentes; mismo idempotencyKey con resultado estable; distintas claves concurrentes sin duplicar; otra empresa no accede; fecha cerrada impide persistencia; reversión compensa exactamente 1,010 y no borra el original. Si hubo caja, incluir esperado, movimiento, cierre y corrección/reversión sin saldo ficticio. Banco: conciliación por cuenta y referencia.
- E2E desde /app/hr/payroll: preparar/revisar/contabilizar, registrar pago de prueba, validar referencia/estado/asiento; reabrir pantalla, verificar estado persistido y restricciones; rechazo con rol sin permiso; formulario y recibo responsivos; reversión conforme al alcance. CI de .NET, Playwright, migraciones y CodeQL verde en candidato exacto antes de integración.

## Estado técnico al 27-dic-2026

La cuenta acreedora de nómina ya existe (2400) y BankAccount posee TenantId, LedgerAccountId, IsActive y CurrencyCode. La rama de devengo está probada por CI; el flujo de pago no está implementado. La sesión de trabajo no dispone de un checkout editable y compilable (.NET ausente en cloud, Windows en solo lectura), y no se publicó código de desembolso sin resolver la conciliación de caja y la prueba transaccional. Este documento registra requisitos y criterios de cierre, no prueba ejecución ni aprobación productiva.