# Aprobación contable de activos: contrato de fase siguiente

El candidato inmutable `FixedAssetAccountingBasis.ValidateCandidate` comprueba una ficha vigente y su revisión, un asiento de adquisición ya contabilizado de la misma empresa y fecha, tres cuentas activas y diferentes de la empresa, un débito neto de adquisición igual al costo, y confirmación explícita del método lineal por mes completo y de la naturaleza contra-activo. No crea ni valida fiscalmente un asiento de adquisición. No permite distribuir automáticamente un asiento global de adquisición entre varios activos.

Este cambio **no persiste una aprobación** ni habilita contabilización. Antes de exponer una operación de aprobación:

- Persistir un agregado por activo con ID/tenant, revisión congelada, usuario/fecha de aprobación, documento fuente vinculado, base/método/fecha de inicio y las tres cuentas. El asiento fuente no debe asociarse a dos activos sin un mecanismo explícito de distribución.
- En una sola transacción, validar actor autorizado, vigencia/cuenta/tenant, revisión, evidencia contabilizada y exclusividad. Los registros históricos no deben autoaprobarse.
- Persistir un movimiento único por tenant, activo y mes; enlazar JournalEntry con SourceType/SourceId del movimiento. El catálogo solo expone tipos Asset/Expense y no una clasificación contra-activo formal; la aprobación exige confirmación expresa de la naturaleza.
- StoreDbContext ya aplica validación del período abierto y bloqueo de tenant en SaveChanges con asientos. JournalEntryConfiguration ya impone unicidad TenantId/SourceType/SourceId. Reutilizarlos para posting y reversión, sin invocar el asiento manual sin vínculo.
- Revertir con un asiento compensatorio idempotente que conserve las líneas originales; bloquear edición financiera/baja hasta disponer de tratamiento explícito de corrección y reconstrucción. No modificar asientos contabilizados.
- Validar pruebas integrales: aprobación sin duplicados, dos usuarios simultáneos, dos tenants, período cerrado, cuenta inactiva, cambio de ficha concurrente, error a mitad de operación, reversión única, conciliación del auxiliar con el libro mayor y ausencia de posting en simulación.

La arquitectura admite la fase durable, pero no se debe habilitar hasta crear su persistencia, permisos y pruebas de integración.


## Fase durable implementada

La autorización explícita persiste `FixedAssetApproval` sin crear asientos. Exige permiso Contabilidad vigente y actor de la empresa, revisión exacta, asiento fuente contabilizado y tres cuentas válidas. Se mantiene una aprobación por activo y un vínculo exclusivo al asiento de adquisición. Los datos de base, método, inicio, revisión, usuario y fecha son históricos e inmutables. Se bloquea la edición y baja del activo aprobado hasta disponer de un proceso de corrección. La simulación existente sigue siendo una estimación independiente; no consume la aprobación ni contabiliza.

No existe posting, movimiento mensual ni reversión automática. Antes de habilitarlos deben comprobarse nuevamente cuentas y fuente, períodos, vínculo y política contable/fiscal. No se crean aprobaciones históricas por migración. La documentación de aprobación no modifica períodos históricos ni asientos publicados.
