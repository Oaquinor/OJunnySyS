# Retención de comprobantes adjuntos

## Estado actual

Los archivos de facturas de proveedores y solicitudes de gastos se conservan en la base de datos, separados de sus metadatos. El servidor limita cada archivo a 8 MB, verifica tipo y firma, deduplica por SHA-256, restringe la lectura a la empresa y responde con `Cache-Control: private, no-store` y `X-Content-Type-Options: nosniff`.

No existe purga automática ni borrado de los archivos mediante la interfaz. Por ello, el comportamiento actual es conservarlos indefinidamente. Esta decisión evita eliminar evidencia contable por una regla global cuya vigencia legal varíe según el documento y la empresa.

## Requisito antes de habilitar purga

Una política futura debe configurarse por empresa e incluir:

- Categoría de documento y fecha desde la que se calcula su plazo.
- Plazo mínimo configurable y retención indefinida como opción.
- Bloqueo por auditoría, litigio, revisión fiscal o solicitud de autoridad.
- Exportación del documento y sus metadatos antes de purgar.
- Registro inmutable de quién solicitó la purga, qué documento se afectó y cuándo.
- Separación entre borrar el contenido binario y conservar los metadatos mínimos de auditoría.

La purga debe permanecer desactivada por defecto hasta que la empresa defina un plazo conforme a su asesoría fiscal y a sus obligaciones locales. No se aplican plazos legales predeterminados en el código.
