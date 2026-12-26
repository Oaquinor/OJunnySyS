# Integración de módulos ERP — 26 diciembre 2026

## Base y alcance

Este candidato parte de `c52d217d18f6751dde75ff65ee213342e41b4d00` (PR #11). Integra cuatro ramas independientes trazables por su commit original. Conserva la arquitectura modular .NET/Blazor/MySQL, permisos, datos históricos y UI. Se revisaron el mandato maestro de cierre, la auditoría funcional de Alegra, el alcance de restaurante y el catálogo conceptual de SJ ERP; no se trasladó código ni datos de SJ ERP.

| Entrega | Alcance verificable | Límites |
|---|---|---|
| Kardex y proveedores (PR #13) | `/app/inventory/kardex`: movimientos persistidos, producto/almacén, saldo de apertura/corte, paginación y CSV. `/app/reports/supplier-statement`: facturas, pagos y créditos aplicados, saldo corrido y CSV. | El movimiento no guarda costo unitario histórico: no se presenta valoración histórica ficticia. El estado de proveedor usa fecha registrada; no sustituye conciliación de auxiliares y mayor ante cambios retroactivos. |
| Activos fijos (PR #14) | Registro tenant-scoped, revisión optimista, categorías/ubicación/referencia, edición e inactivación y vista previa lineal con residual. Ver `docs/modules/FIXED_ASSETS_PHASE_1.md`. | Referencia documental aún textual; no vincula compra ni capitaliza. No postea asientos, ni elimina, ni certifica criterio fiscal. |
| Restaurante (PR #12) | Comandas/mesas, estaciones cocina/barra y pagos por POS con pruebas específicas; se preserva el motor de checkout, permisos e importes. | No equivale al alcance integral de restaurante: disponibilidad y reserva por ingrediente, merma, operación multi-sucursal, estaciones/roles independientes, recuperación completa, división/unión avanzada y políticas de propina/fiscal requieren verificación adicional. |

| Nómina (PR #15, checkpoint verde) | Vista previa de cálculo y guardas explícitas, pruebas de dominio. | No certifica nómina fiscal, conceptos persistentes ni pago; el nuevo escenario UI de un commit posterior no forma parte de este checkpoint. |

## Módulos ya presentes; no confundir presencia con aprobación total

- Gestión comercial: clientes, CRM, productos, listas de precios, proveedores y compras. Nómina/reclutamiento, producción, taller, formación y bienes raíces son módulos existentes con alcance propio limitado.
- Ventas: POS y caja, cotizaciones, factura administrativa, recibos, cartera, devoluciones/abonos, conduce contextual postventa. No se reconstruye el motor existente.
- Contabilidad: catálogo, diario, balance, centros de costo, períodos, presupuestos, gastos, bancos, anticipos y cartera. El cierre anual es una propuesta CSV, no posteo de cierre aprobado.
- Reportes: ventas, caja, flujo, estados financieros, rentabilidad, centros de costo, cartera, exportaciones, diseñador y los dos reportes nuevos. La impresión/exportación de tipos sin dataset real no se habilita artificialmente.
- Empresa y plataforma: usuarios/roles, parámetros, permisos, auditoría, suscripciones y comprobantes electrónicos con límites de entorno.

## Pendientes explícitos de cierre integral

1. Activos: adquisición real desde compras/saldo inicial sin duplicar capitalización; políticas versionadas, puesta en uso, períodos y aprobaciones; posteo idempotente, baja/traslado/mejora y reversión; auxiliar vs mayor.
2. RRHH/nómina: ficha/contratos, incidencias/licencias, conceptos y vigencias, cálculo y aprobación, pago, recibos privados y conciliación. No inventar normativa laboral/fiscal.
3. Venta/compra/inventario: pedido previo y despachos parciales sin doble salida, facturación recurrente y compras de servicio sin stock ficticio; saldo inicial integral y valoración histórica con costos persistidos; lotes/series/vencimientos cuando sean necesarios; conciliación de auxiliares a fecha.
4. Restaurante: completar las pruebas de mesero–cocina–caja por rol, estación y sede, pérdida de respuesta, concurrencia, reservas/merma y saldo final; no anunciar reserva o merma sin una política/modelo consistente.
5. Contabilidad y gerencia: presupuesto comprometido/ejecutado por proyecto, cierre anual real y reversión, reglas contables por evento, conciliaciones y reportes por compras/gastos; comisiones/metas, multimoneda y multiempresa avanzada/consolidación según alcance aprobado.
6. Fiscal: 606/607/608, IT-1/IR-17/IR-3 según aplique y validación normativa; no emitir ni declarar contra DGII sin autorización/certificación.
7. Operación externa: CardNET/SMTP real, impresoras físicas, backup/restauración, observabilidad, seguridad operativa, retención legal y pruebas de despliegue. POS fuera de red aún conserva borradores/recuperación; no promete confirmar una venta offline.

## Puerta de salida

La CI del merge exacto debe aprobar build, migraciones, publicación, suites .NET, Playwright y CodeQL. Las pruebas automatizadas aisladas no sustituyen la aceptación comercial, fiscal o de hardware. No se fusiona a main ni se despliega desde este candidato de revisión.
