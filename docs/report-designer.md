# Diseñador de documentos y reportes

El diseñador del archivo `Diseñador de Reportes.zip` se adapta como experiencia Blazor nativa en `/app/reports/designer`. Se conservan el editor por paneles, el centro de reportes, el catálogo de componentes, la búsqueda, las pestañas de componentes/campos/capas/estilos, la configuración de página, las guías, el zoom y las propiedades contextuales. No se publica el runtime React ni sus datos simulados/localStorage.

## Capacidades integradas

- Centro de reportes con búsqueda, filtro de favoritos, vistas previas y apertura de plantillas guardadas.
- Diseños independientes por empresa, almacenados en MySQL mediante `ReportTemplate`, con revisiones y control de concurrencia.
- Edición del nombre y tipo de documento; formatos A4, Carta, Legal y térmico de 80 mm; orientación y márgenes.
- Componentes de texto, imagen por URL, logotipo/figura, tabla de productos, línea, gráfica de ventas, firma, QR, numeración y marca de agua. El QR genera un SVG local a partir del contenido resuelto, compartido por el editor y el recibo personalizado; conserva la zona blanca del código y no depende de una imagen remota. Los campos sin resolver y los contenidos que superan 1.500 bytes UTF-8 muestran un aviso. El código de barras usa Code 128, con hasta 80 caracteres ASCII imprimibles, y genera un SVG local con zona blanca y leyenda de texto. Editor y recibo comparten el componente; campos sin resolver o valores inválidos muestran un aviso. El codificador proviene de [ZXing.Net](https://github.com/micjahn/ZXing.Net), con licencia Apache-2.0. Una prueba rasteriza las barras del SVG y lo decodifica para comprobar la correspondencia con el número original; queda pendiente validar cada impresora y lector físico.
- Espacio de trabajo con búsqueda de herramientas, panel de capas seleccionables, temas de marca, campos dinámicos conectados, zoom y guías visuales; el inspector separa propiedades de diseño, fuentes de datos y ajustes de papel.
- Inserción de campos dinámicos de empresa y reporte, edición de ancho/tamaño/color, orden por arrastre, reordenamiento, duplicación, bloqueo, deshacer y rehacer.
- Vista previa, impresión del documento y exportación CSV de los totales diarios que entrega el reporte de ventas real.
- Datos de empresa, catálogo y ventas cargados desde servicios del tenant autenticado. La página requiere rol de Administrador o Encargado.

La publicación del prototipo React de origen era únicamente local y no compartía permisos ni estado. En OJunnySyS, guardar persiste una plantilla versionada en la empresa autenticada; los campos de empresa, catálogo y totales de venta se resuelven desde servicios del sistema. La impresión y exportación operan sobre los datos disponibles del sistema.

## Órdenes de compra

Desde Compras, **Imprimir orden** abre `/app/purchases/{id}/print`. La consulta por ID conserva el aislamiento por empresa y los costos, cantidades e impuestos históricos de la orden. El formato estándar A4 incluye proveedor, referencia, estado, detalle y totales. No registra recepción, pagos ni movimientos de inventario.

Los usuarios con permisos de compras y reportes pueden seleccionar una plantilla activa de tipo **Orden de compra**. Los campos `compra.numero`, `compra.proveedor`, `compra.fecha`, `compra.referencia`, `compra.subtotal`, `compra.impuestos`, `compra.total` y la tabla `compra.detalle` se resuelven con ese documento. El editor usa la última orden accesible como vista previa solo si el usuario tiene permiso de compras. El componente compartido `ReportTemplateLayout` recibe campos y un detalle renderizable; no consulta repositorios. Conserva el detalle aunque el diseño omita una tabla, y la vista de compra conserva identidad y totales fuera del contenido editable.

La integración de compras admite texto, imagen HTTPS, líneas, firmas, QR, Code 128 y tabla. `ReportPaperSettings` comparte ancho, orientación y márgenes entre el editor y la salida: A4, Carta y Legal admiten orientación vertical/horizontal; los rollos mantienen su ancho físico de 58/80 mm y calculan una altura continua según el documento. El botón de impresión aplica ese formato al diálogo del navegador. Playwright verifica las dimensiones físicas de Carta horizontal y la salida de una página continua para ambos rollos mediante PDF de Chromium; la validación con impresoras físicas sigue pendiente. Las fuentes para gráficas de compras quedan pendientes y el exportador CSV del diseñador todavía corresponde al resumen de ventas.
