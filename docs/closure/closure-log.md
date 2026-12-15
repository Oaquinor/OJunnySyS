# Cierre verificable de OJunnySyS

Fecha de inicio: 2026-12-11. Rama local: `codex/tenant-role-permissions`.
Base: `60ce9a37b2789af1274230a96dc6a48e3cb487d5`.
Mandato recibido: SHA-256 `788E4E48BA54505C394E525F0B14B65CC7550EAD4637E2874AD925FB9B3DFB6C`.

## Reglas de ejecución

- Se preservan los cambios locales de precios manuales, su snapshot y migración. No representan una función terminada ni una versión publicada.
- No hacer push, merge, despliegue, DML de producción, pagos ni envíos reales sin autorización separada.
- Las verificaciones MySQL usan `IntegrationTestDatabase`, que crea un esquema temporal con identificador aleatorio y limpieza propia. No se registran credenciales ni datos personales.
- `closure-matrix.csv` contiene 62 rutas extraídas del código actual a partir de los 64 componentes del inventario entregado. Las rutas siguen sin aceptación visual; identificarlas no las aprueba.

## Decisiones

**C-01: estado comercial bruto.** Se conservan venta, cobro y nota de crédito completos y se agrega el desembolso del reembolso como un movimiento separado. Así una nota de 70 con aplicación de 40 a deuda y reembolso de 30 reduce la posición comercial en 40. El saldo inicial usa exactamente el mismo criterio. Los indicadores distinguen ventas, cobros, notas y reembolsos; el pie de tabla/CSV mantiene totales brutos de débitos y créditos. Los anticipos existentes continúan formando parte de la posición comercial: este estado no sustituye la conciliación CxC/anticipos/mayor de C-02/C-12.

## Evidencias

| ID | Estado | Evidencia | Falta para cerrar |
|---|---|---|---|
| F0 | En curso | Base preservada; matriz de 62 rutas creada | Baseline de suites, reproducción de fallos CI, cobertura visual y permisos por ruta |
| C-01 | Confirmado con evidencia | Regresión MySQL falla antes de corregir: esperado 0, obtenido -100.00; pasa después para total/mixto, períodos y dos empresas. Flujo real de venta, impuesto, descuento, devolución y asientos aprobado. Aplicación: 38/38. Playwright C-01 aprobado con API, CSV y capturas 1366×768/390 px | Mantener regresiones; los cortes de cartera y semántica de registro siguen en C-02/C-06. Ver `c01-evidence.md` |
| C-02 | Confirmado con evidencia y límite histórico explícito | Regresiones CxC/CxP antes/después; corte por fecha contable; cobros futuros excluidos; GRNI por recepción; historial incompleto rechazado. MySQL 70 aprobadas + 1 opcional omitida; ampliación legacy 1 aprobada; Playwright C-01/C-02 2 aprobados. Ver `c02-evidence.md` | Mantener regresiones; semántica integral de fechas C-06 y conciliación C-12 siguen pendientes |
| C-03 | Implementado; aceptación de interfaz en curso | Operación persistida, clave tenant única, fingerprint, actor, transacción, saldos originales. MySQL con concurrencia, auditoría, dos empresas y respuesta perdida después del commit aprobado. Web compila sin errores; Playwright de API/formulario y captura móvil aprobado. Ver `c03-evidence.md` | Automatización específica de desconexión del circuito Blazor; mantener regresiones |
| C-04 | Corregido y confirmado en QA local | Fuentes explícitas para factura, ventas y compra; tipos sin fuente quedan sin impresión/CSV. Unit tests y dos recorridos Playwright: fuente de ventas/exportación y bloqueo de tipos no soportados; diseñador permite mover/redimensionar y rollo POS 58 mm. Ver `qa-candidate-2026-12-15.md` | La matriz de formatos soportados todavía requiere aceptación documental completa; no se certifica salida PDF de todos los tipos |
| C-05 | Corregidos los casos reproducidos; QA local confirmado | 12/12 Playwright focalizados: abono CxC, flujo completo de compras/pago, límite de plan y verificación luego de recargar, POS a 1366×768, resumen responsive y filtros de período; se corrigieron esperas/flakiness en las pruebas | Falta repetir el CI remoto integral contra el SHA fuente y terminar la matriz de rutas/permisos; no equivale a aprobación de release |
| C-06 | Por implementar | Fechas de emisión y contabilización requieren semántica explícita | Datos, UI y corte consistentes sin modificar períodos cerrados |
| C-07 | Por implementar | Devolución reingresa al almacén original | Política de disposición y recorrido seguro de mercancía dañada |
| C-08 | Por implementar | Política de CXC actual agrupa consulta/escritura | Permisos por acción y regresiones UI/servicio/API |
| C-09 | Incompleto local | Cambios de precios manuales previos preservados | UI, motivo, borradores, impresión, revisión, autorización, migración y pruebas |
| C-10 | Implementado y confirmado localmente | Búsqueda en almacén filtra por nombre/SKU/código; MySQL verifica el artículo 101, disponibilidad >0, stock cero y otra ubicación; Playwright confirma búsqueda/selección por SKU. Suite completa: 72/72 pruebas MySQL | Revisar las otras búsquedas de producto para demostrar que no suponen un universo truncado; véase `qa-candidate-2026-12-15.md` |
| C-11 | Limitación actual | Cantidades enteras | Definir/migrar unidades y precisión en la cadena completa; no prometer fracciones |
| C-12 | Por implementar/verificar | Controles existentes no constituyen cierre global | Auditoría, claves tenant, conciliación, restauración y matriz fiscal/operativa |

No se ha declarado aprobada ninguna fase ni autorizado un piloto comercial.
