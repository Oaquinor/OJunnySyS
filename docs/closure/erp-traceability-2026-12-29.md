# Trazabilidad ERP — 29 diciembre 2026

Base auditada: fase 3 exacta sobre bb50627ca29dd78a5a6919d41b9eb2c010862a15; candidato SHA256 C019EC4A68C9D8C1132AB27B8326F17E768F95EDE7BEB89556B3B52404A30A94, 105 rutas modificadas, 372 pruebas .NET aprobadas, 65/65 escenarios Playwright sin reintento, 143 migraciones y smoke Release. Consolidación del alcance registrado en mandato, hoja de ruta, catálogo conceptual de SJ ERP, auditoría Alegra y documentos de cierre; no reutiliza código o datos privados de SJ ERP. No equivale a inspección visual contemporánea de todas las rutas ni certificación productiva. Las etiquetas históricas de closure-matrix.csv son de aceptación pendiente, no necesariamente ausencia de código.

**V:** funcional implementado y con evidencia focal histórica o fase 3. **P:** parcial/cobertura incompleta. **B:** depende de regla de negocio, aprobación o prueba externa.

| Área / proceso | Estado | Evidencia y pendiente |
|---|---|---|
| Empresa, workspace, sucursal/almacén, usuarios, roles, permisos, suscripciones, navegación | V/P | TenantRoleSecurityIntegrationTests, brand-shell 390/1440. Rutas/permisos por acción, revocación y aislamiento; C12. Consolidación financiera multiempresa no certificada. |
| Clientes, CRM, contactos, actividad, oportunidades, tareas, segmentos | V/P | /app/customers y /app/crm, CustomerCatalogIntegrationTests. Ciclo completo de estados y permisos, comunicaciones externas sujetas a autorización. |
| Productos, grupos/subgrupos, categoría, precio, código de barras, atributos, importación CSV | V/P | /app/products, /app/products/import, /app/products/prices, CustomFieldIntegrationTests. UOM y fracciones transversales, lote/serie/vencimiento si aplica. |
| Cotización y conversión | V/P | SalesQuoteTests, PurchaseAccountingIntegrationTests. Pedido previo, despacho parcial sin doble salida, factura recurrente según contrato documentado. |
| Facturación administrativa, descuentos, cobro inicial, precio manual | V/P | C09 fase3 validado; motivo/actor/referencia/revisión/replay/impresión. Fiscal/hardware y C06/C12 requieren cierre separado. |
| POS, caja/turno, terminal, vendedor, espera, pagos mixtos, recibo, devolución | V/P | QA5350/5351, WASM, fase3 e2e. C07 disposición, C11 fracciones, C12 conciliación y roles. |
| Cartera CxC, cobros, historial/reversión, anticipos, estado de cliente | V/P | C01/C02/C03; C08 fase4 gate técnico local cumplido, MySQL87+1 opcional y Playwright66/66; publicación y CI pendientes, C06 fechas y C12 mayor. Anticipos mantienen permiso integral legacy hasta contrato separado. |
| Compras, proveedores, solicitud/aprobación/orden/recepción/factura/pago, CxP, anticipo/NC proveedor | V/P | PurchaseAccountingIntegrationTests y PurchaseRequestWorkflowIntegrationTests. Contratos con enteros requieren C11; servicio sin stock ficticio, GRNI y auxiliares por fecha. |
| Almacenes/inventario, movimientos, transferencias, conteo/ajuste, costo | V/P | QA5344/5345 verifican cantidad decimal(18,4), traslado y recepción parcial. C11 cadena completa/UOM; C07 disposición/quarantine. |
| Kardex histórico, saldos, filtros, CSV | V/P | Fase2 costo/referencia de evidencia por origen. Transferencias/aperturas sin evidencia quedan desconocidas; no inventar valoración histórica. |
| Producción/recetas | V/P | /app/inventory/production; consumos, rendimiento, merma, lotes y conciliación requieren ampliar evidencia. |
| Restaurante, comandas/mesas, estaciones, recetas, pago | V/P | RestaurantStationAuthorizationIntegrationTests, QA5376/5378, acumulación ingrediente PR28. Merma/reservas, multi-sede, traslado/división/unión y políticas propina/fiscal. |
| Bancos, conciliación, extracto, tesorería | V/P | BankReconciliationIntegrationTests. C12 conciliación por documento, restore y cambios retroactivos. |
| Gastos operativos, aprobación, recurrencia | V/P | ExpenseApproval/RecurringExpenseIntegrationTests. C06 fechas y C12 conciliación; prueba cancelación/reversión por permiso. |
| Contabilidad, mayor, catálogo, diario, centro costo, períodos, estado financiero, flujo de efectivo | V/P | AccountingPeriodPostingGuardTests. C06 y C12; presupuesto comprometido/ejecutado por proyecto. Multiempresa/multimoneda, consolidación/comisiones/metas requieren evidencia y contratos. |
| Cierre anual | P/B | Propuesta CSV, no posteo autorizado. Políticas, cuentas, períodos, reversión y resultado acumulado. |
| Activos fijos | V/P/B | Fase2 aprobó base con evidencia y congelamiento. Falta depreciación/posteo/reversión, rectificación, traslado/mejora/baja y auxiliar/mayor; política fiscal aprobada. |
| RRHH/nómina | V/P/B | Borrador editable/calculo/revisión PR30 y contrato de pago en docs/audits; ficha/contrato, incidencias/licencias, conceptos, vigencia, pago/recibo y conciliación. No inventar TSS/impuestos ni transferencias. |
| Reclutamiento | V/P | OM009 fase1 doble aprobación, perfil privado, agenda/expediente; falta publicación externa, consentimiento, evaluación humana estructurada, maestra de puestos y contratación de extremo a extremo. |
| Cooperativa | V/P/B | OM011 fase1+3 afiliación/ahorro/confirmación independiente y dictamen interno. Tasa, plazo, amortización, mora, desembolso, reversión, nómina, contabilidad requieren política aprobada; no crear crédito contractual ni mover dinero. |
| Taller/órdenes de servicio/equipo/diagnóstico/presupuesto/entrega | V/P | /app/workshop; completar QA de repuestos, inventario, factura, costos y permisos. |
| Formación/capacitación | V/P | /app/training; ciclo cursos/cohortes/inscripción, permisos, reportería y costos si corresponde. |
| Bienes raíces | V/P | /app/properties, inmuebles y visitas; documentos, accesos, estados, no inferir contrato/cobros. |
| Reportería por empresa, ventas/caja/tesorería/contabilidad/centro costo/rentabilidad/auxiliares/Kardex, diseñador | V/P | C01/C02/C04 y fase1-2, pruebas CSV. Conciliar cada filtro y cada dataset; no habilitar impresión de fuentes inexistentes. Compras/gastos/proyectos/comisiones/metas y cobertura de rutas aún abierta. |
| Fiscal RD: NCF, eCF, recepción/salida, representación, 606/607/608, IT-1/IR-17/IR-3 | P/B | ElectronicFiscalSalesRepositoryIntegrationTests, DgiiIncomingFiscalReceptionTests. Formatos oficiales vigentes, homologación, impuestos/retenciones, conciliación y credenciales. No emitir/declarar producción. |
| Documentos privados, conservación, retención, auditoría | V/P/B | AttachmentLegalHoldHistoryIntegrationTests, SensitiveReadAuditIntegrationTests; política de retención por categoría y purga aprobada, sin borrar automáticamente. |
| POS offline, pasarela, SMTP, impresión física y red | P/B | Borradores cifrados, recuperación/replay, PWA, CardNET checkout. Venta nueva offline no implementada; cola durable, conflictos, identidad, auditoría, impresión; pasarela/SMTP/hardware homologados. |
| Operación/backup/restore/observabilidad/seguridad/despliegue | V/P/B | CI+CodeQL, backup cifrado, probes salud; C12 restore de candidato y conciliación, métricas/alertas, hosting y seguridad operativa. |

## Dependencias siguientes

1. C08: acceso por acción y actor vigente, compatibilidad legacy, UI/API/repositorio, pruebas de negativo y positividad sin tocar anticipos.
2. C06: fecha de emisión, creación UTC, fecha negocio y fecha contable por documento; pruebas cruce mes/año, período cerrado/apertura, pagos/reversión/devoluciones/gastos/compras/caja. No reconstruir históricos.
3. C07: SaleReturnLine.IsDamaged y EfSalesRepository.CustomerReceipts.cs ya diferencian vendible (1200) vs dañada (6000), QA5350 probó 0.375 y 0.125. Falta política disposición/quarantine y costo desconocido, motivos y autorización. Probar stock/asiento/Kardex/sin doble reposición.
4. C11: transferencias/conteos/recepción parcial y venta/devolución ya decimales por tramos. StoreContracts.cs PurchaseLineDto, PurchaseRequestLineRequest, SupplierInvoiceLineRequest, CreateSupplierCreditNoteLineRequest y CreatePurchaseLineRequest todavía usan int; migrar cantidades aprobadas decimal(18,4), conservar importes/prorrateos, probar 2.5 unidades y compra/recepción/NC/UOM.
5. C12: reconciliación auxiliar–mayor por ventas/recibos/NC/anticipos/CxP/GRNI/inventario/caja/banco; fuente/empresa/corte, restauración sintética y auditoría/clave idempotente. Evidencia separada de aceptación fiscal, productiva y hardware.

Los bloqueos externos siguen explícitos; no inventar reglas, cuentas, transacciones ni homologación. La matriz se complementa con cierre por ruta, acción, permiso negativo, prueba y artefacto exacto.