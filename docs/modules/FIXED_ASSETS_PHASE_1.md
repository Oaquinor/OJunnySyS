# Registro de activos fijos — fase inicial

## Alcance que sí queda en esta fase
- Registro persistente por empresa (tenant): código único por empresa, nombre, categoría, fecha y costo de adquisición declarados por el usuario, valor residual estimado, vida útil estimada, ubicación y referencia documental de texto.
- Edición con control de revisión/concurrencia, activación/desactivación sin borrar historial, filtros y consulta.
- Vista previa de depreciación lineal mensual con redondeo a dos decimales; el último período se ajusta para alcanzar exactamente el valor residual.
- Migración aditiva que crea una tabla vacía nueva. No modifica compras, inventario, períodos ni asientos.
- La vista previa comienza en el mes de adquisición, sin prorrateo diario. Es una convención explícita de la vista de gestión, no una regla fiscal o contable validada.

## Controles
- La API y la pantalla requieren el permiso existente de Contabilidad.
- La consulta aplica el filtro de tenant del contexto; el índice único del código incluye TenantId y la tabla tiene FK a Tenants.
- La referencia documental es texto libre y no demuestra ni valida una factura/compra.
- No se contabilizan asientos, no se actualiza inventario y no hay datos precargados.

## No incluido y necesario antes de integrar el ciclo contable
1. Vincular a factura/recepción de compra real y evitar doble capitalización.
2. Definir políticas contables/fiscales por categoría, método, inicio de uso, prorrateo, mejoras y componentes con asesoría autorizada.
3. Validar períodos abiertos, permisos específicos y flujo de aprobación.
4. Generar asientos con cuentas de activo/depreciación/acumulada, idempotencia, auditoría, reversión y conciliación contra el mayor.
5. Baja/venta/traslado/depreciación parcial, reversión y reporte auxiliar vs mayor.
6. Prueba de integración en BD aislada con dos empresas, índices y permisos; no se ha ejecutado desde este cambio.

Por tanto, esta fase es un registro operativo y una calculadora de vista previa; no está lista para declarar activos contabilizados ni reemplaza la revisión contable.
