# QA de cierre: valoración de Kardex y base contable de activos

Fecha: 28–29 de diciembre de 2026. Candidato integrado sobre `bb50627ca29dd78a5a6919d41b9eb2c010862a15`. Incluye íntegramente la etapa de reclutamiento, cooperativas, reportería y seguridad (véase su informe).

## Alcance verificado

- Kardex: conserva cantidades, costo unitario, importe y referencia a evidencia disponible en la recepción, consumo, devolución, ajuste o devolución al proveedor. Los costos históricos no comprobables, saldos iniciales y transferencias sin evidencia se distinguen como desconocidos; no se inventa ni se recalcula retrospectivamente el costo. Página y CSV utilizan el mismo filtro y muestran importe con signo y cobertura de movimientos. No se genera asiento nuevo.
- Activos fijos: aprobación explícita por permiso contable, comprobación del activo y cuentas distintas, fuente contable de adquisición publicada y monto/fecha, revisión y bloqueo por empresa y activo, registro de responsable y fecha, auditoría, rechazo de edición/desactivación posterior. Se congela la base aprobada. No se contabiliza depreciación ni se revierte un asiento.

## Evidencia de pruebas aisladas

- Release: compilación sin advertencias ni errores.
- 367 pruebas .NET aprobadas: 198 dominio, 51 aplicación, 85 integración MySQL, 33 web. Una prueba opcional de PFX externo omitida. Cero fallos en las ejecuciones finales.
- 141 migraciones aplicadas desde cero en MySQL 8.4.3 aislado, consistencia modelo/snapshot EF verificada, SQL idempotente generado.
- 2/2 escenarios dirigidos de navegador sin reintentos. Compra desde solicitud hasta pago, recepción de dos unidades a 240.0000, valor Kardex 480.00, misma exportación. Activo con adquisición contabilizada de 1200.00, aprobación persistida y bloqueo de desactivación.
- Regresión de 64 escenarios Playwright: 63 aprobados al primer intento; rentabilidad aprobó en reintento. Se ajustó únicamente la espera de disponibilidad del terminal POS en la prueba; repetición con base sintética limpia, 3/3 aprobados sin reintentos. Repetir sobre la base ya modificada por la suite no era válido porque esa suite establece deliberadamente un límite de 16 productos; no se alteró el control del plan.
- Pruebas con datos de ficción, sin operaciones remotas, sin acceso a producción.

## Límites todavía abiertos

- Kardex: no pretende ser valoración histórica completa ni saldo valorizado por almacén; las transferencias/aperturas no verificadas permanecen sin costo. Se requiere evidencia dirigida adicional por cada origen específico de costo.
- Activos: falta un procedimiento autorizado de rectificación de base aprobada, validación de políticas/métodos de depreciación, contabilización/reversión y conciliación. La selección de asiento en la interfaz se limita a su búsqueda disponible.
- Los desembolsos de cooperativa, obligaciones regulatorias, fiscalización, pagos, hardware, retención de documentos y despliegue productivo no se autorizan por estas pruebas. Los requisitos comerciales deben validarse explícitamente.

Candidato local para revisión. Ningún commit remoto, integración a main o despliegue realizados en esta etapa.

Release publicado solo en carpeta de QA: salida de dotnet publish correcta, ausencia de archivos PFX/PEM/KEY/env en el paquete; HTTP 200 en login desde artefacto publicado (raíz de contenido del paquete) con clave cifrada sintética. Playwright de shell/POS WASM a 390/1440 px: 1/1 aprobado sin reintentos.
