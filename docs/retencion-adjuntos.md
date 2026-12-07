# Retención de comprobantes adjuntos

## Estado actual

Los archivos de facturas de proveedores y solicitudes de gastos se conservan en la base de datos, separados de sus metadatos. El servidor limita cada archivo a 8 MB, verifica tipo y firma, deduplica por SHA-256, restringe la lectura a la empresa y responde con `Cache-Control: private, no-store` y `X-Content-Type-Options: nosniff`.

No existe purga automática ni borrado de los archivos mediante la interfaz. Por ello, el comportamiento actual es conservarlos indefinidamente.

La pantalla `/app/document-retention` ofrece un inventario tenant-scoped de los metadatos de adjuntos de facturas de proveedores y solicitudes de gasto. Permite aplicar o liberar un bloqueo legal con motivo y control de concurrencia. Cada acción agrega un evento inmutable con empresa, tipo e identificador del adjunto, número del documento padre, nombre y huella del archivo, acción, motivo, actor, fecha UTC y revisión resultante. El historial conserva por separado la aplicación y cada liberación, se consulta con el permiso de conservación y no incluye el contenido binario. No calcula una fecha legal de borrado. El bloqueo es una protección inicial; no equivale a una política completa de retención por categoría.

Cada fila también permite exportar el comprobante como un ZIP autenticado tenant-scoped. El paquete incluye el archivo original y un `manifest.json` con tipo y número del documento, fecha, tamaño, tipo MIME, huella SHA-256, fecha de carga y fecha de exportación. La exportación vuelve a calcular la huella y se cancela si no coincide con los metadatos. El acceso se audita como `PrivateAttachmentArchiveExport`; la respuesta usa `no-store` y `nosniff`. La exportación no elimina ni modifica el adjunto.

## Base de retención para República Dominicana

El Código Tributario dominicano establece un mínimo de diez años para conservar libros, registros y comprobantes vinculados a las operaciones, y mantiene disponible por ese mismo término el almacenamiento electrónico que procesa información imponible. La DGII también indica que los e-CF emitidos y recibidos deben conservarse por un período no menor de diez años. La conservación digital está sujeta a los requisitos de la Ley 126-02 y los artículos 7 y 8 del Decreto 254-06; el sistema no declara por sí solo que cada archivo cargado satisfaga esos requisitos.

Referencias oficiales: [Código Tributario, arts. 44 y 50](https://www.dgii.gov.do/legislacion/codigoTributario/Cdigo%20Tributario/Titulo1.pdf#page=12), [consulta técnica de la DGII sobre almacenamiento digital](https://dgii.gov.do/legislacion/consultas/Consultas%20Tecnicas%202022/Mayo/Consulta%209-Almacenamiento%20digital%20de%20libros%20contables.pdf) y [criterio DGII sobre conservación de e-CF](https://ayuda.dgii.gov.do/conversations/facturacin-electrnica/ca4278se-debe-seguir-almacenando-los-comprobantes-fiscales-electrnicos-como-se-hace-con-los-comprobantes-en-papel/5f3c17ca8cd858ce87aac2c4).

## Requisito antes de habilitar purga

Una política futura debe configurarse por empresa e incluir:

- Categoría de documento y fecha desde la que se calcula su plazo.
- Para documentos fiscales y contables de República Dominicana, plazo nunca menor a diez años; se permite conservarlos por más tiempo o indefinidamente.
- Tipo de fecha normativa que inicia el cómputo, definido por categoría documental; no asumir que la fecha de carga equivale a la fecha de operación.
- Bloqueo por auditoría, litigio, revisión fiscal o solicitud de autoridad.
- Exportación del documento y sus metadatos antes de purgar.
- Registro inmutable de quién solicitó la purga, qué documento se afectó y cuándo.
- Separación entre borrar el contenido binario y conservar los metadatos mínimos de auditoría.
- Historial inmutable y consultable de cada aplicación y liberación del bloqueo, sin sobrescribir eventos anteriores.

La purga permanece desactivada por defecto. La evidencia disponible establece un mínimo de diez años para documentos fiscales y contables en República Dominicana, pero no basta para elegir automáticamente la fecha inicial de cada categoría ni resolver extensiones por períodos no prescritos, auditorías u otras obligaciones. Una política futura no puede habilitar una purga antes del mínimo legal y debe conservar el bloqueo hasta que esas reglas estén representadas y verificadas por categoría. El historial append-only de bloqueos tampoco habilita el borrado ni sustituye una exportación previa.
