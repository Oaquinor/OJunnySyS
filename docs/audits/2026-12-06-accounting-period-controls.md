# Control de cierres contables

## Alcance

Se añadió `/app/accounting/periods` para cerrar meses finalizados y reabrirlos con motivo. El permiso requerido es `AccountingManage`. El calendario muestra los doce meses del año, el usuario/fecha y motivo del último cierre, y la última reapertura.

El cierre es una protección de contabilización: no crea un asiento de regularización anual ni traslada resultados a patrimonio. Esta política depende del catálogo de cuentas de cada empresa y permanece pendiente.

## Regla transversal

`StoreDbContext.SaveChanges` y `SaveChangesAsync` detectan cualquier alta, modificación o eliminación de un `JournalEntry`. Dentro de una transacción, toman `Tenants FOR UPDATE`, consultan los meses cerrados del tenant activo y rechazan la escritura si la fecha del asiento cae dentro de un período cerrado. Cubre las rutas de ventas, gastos, pagos, compras, caja, inventario y asientos manuales sin duplicar la regla en cada repositorio.

El cierre y la reapertura toman el mismo bloqueo de tenant. La revisión optimista protege cambios concurrentes; la auditoría conserva los cambios de estado y el motivo permanece en el registro del período.

## Evidencia

- `AccountingPeriodControlTests`: valida transiciones, motivos y revisión optimista.
- `AccountingPeriodGuardQueryTranslationTests`: valida el filtro tenant-scoped y la traducción MySQL de `FOR UPDATE`.
- `AccountingPeriodPostingGuardTests`: preparado para verificar con MySQL que un asiento del mes cerrado se rechaza y uno de mes abierto se guarda; omitido en esta sesión al faltar `OJUNNYSYS_TEST_CONNECTION`.
- Compilación Release de la solución sin advertencias/errores.
- `dotnet ef migrations has-pending-model-changes`: sin cambios pendientes.

## Límite actual

La regla de aplicación evita asientos nuevos o modificados a través del `StoreDbContext`. Operaciones administrativas SQL directas no pasan por esta regla y deben limitarse a personal autorizado. El bloqueo de MySQL, el modelo y la migración están preparados para probarse en una base aislada.
