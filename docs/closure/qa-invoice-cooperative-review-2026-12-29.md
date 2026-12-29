# QA de cierre: precios manuales y revisión de solicitudes cooperativas

Fecha: 29 de diciembre de 2026. Candidato integrado sobre bb50627ca29dd78a5a6919d41b9eb2c010862a15. Incluye los cambios de las etapas previas (reclutamiento, cooperativa, reportería, seguridad, Kardex y bases de activos). La etapa 1 fue publicada aparte en PR #32 y no se fusiona aquí.

## Alcance validado

- Facturación administrativa: autorización específica por empresa y actor para precio manual por artículo, importe y motivo, referencia del precio de catálogo, moneda de la empresa, revisión/hash, borrador y revisión persistidos, emisión/reintento idempotente. Mantiene impuestos y vínculos con el precio de origen; el motivo interno no aparece en la impresión para el cliente. No modifica el flujo de cotizaciones ni POS.
- Cooperativa: solicitud de préstamo y revisión interna favorable/no favorable, motivo, evidencia, usuario y fecha; permiso independiente, actor distinto, revisión de concurrencia y estado final; no se crea contrato, tasa, desembolso, mora o registro contable.
- Corrección de interfaz detectada durante la regresión: en edición rápida de precio/motivo, el callback Blazor podía referirse a una instancia inmutable anterior de la línea. Se cambian los setters a localizar por ProductId y modificar la instancia actual, manteniendo descuentos y demás propiedades. Se agregó prueba de dos eventos consecutivos sin esperar el render.

## Evidencia

- 372 pruebas .NET aprobadas: 200 dominio, 53 aplicación, 86 MySQL integración, 33 web. Una prueba opcional de PFX externo omitida. Pruebas sobre MySQL 8.4.3 aislado; no se emplearon datos reales. El caso previo de nombre de usuario de fixture duplicado se corrigió exclusivamente en la preparación de prueba.
- 143 migraciones aplicadas, incluidas 20270210000000_SaleManualPriceReferences y 20270211000000_CooperativeLoanReview. Modelo EF/snapshot sin pendientes; SQL idempotente generado. Únicamente cambios nuevos de tres campos de referencia/motivo de venta y cuatro campos de revisión de solicitud.
- Regresión inicial Playwright: 64 aprobadas y un caso intermitente de precio manual que pasó en reintento; se investigó la causa de raíz y no se clasificó como simple demora. Repetición enfocada 3/3 sin reintentos después de la corrección; nueva ejecución completa de 65 escenarios aprobados al primer intento, 0 fallos y 0 reintentos.
- Compilación Release sin advertencias/errores al corregir la interfaz; 33 pruebas web repetidas con cero fallos. Artefacto local publicado en carpeta de QA, login HTTP 200 y recorrido de shell/POS en viewport móvil 390 px y escritorio 1440 px aprobado 1/1 sin reintentos. El paquete no incluye archivos privados de claves, certificados ni variables de entorno.
- No hubo accesos a producción, operaciones remotas, despliegue ni publicación de las fases 2 y 3.

## Límites y siguientes decisiones

C09 queda verificado en la facturación administrativa en este alcance. No sustituye revisión de políticas comerciales, contabilidad, factura fiscal, emisión física ni pruebas con datos autorizados del negocio. La revisión cooperativa no equivale a aprobar un crédito financiero contractualmente: faltan reglas de tasas, plazos, desembolsos, comisiones y contabilidad.

Permanecen tareas de C06 (semántica de emisión/contabilización), C07 (disposición de dañados), C08 (permisos CxC), C11 (medición de cobertura de fracciones y redondeos) y C12 (auditoría/recuperación/conciliación integral), además de retención documental, POS offline, homologación fiscal y hardware. No se certifica el cierre total o preparación productiva. Solicitar autorización para publicar este candidato exacto y ejecutar CI/code review antes de fusionar o desplegar.
