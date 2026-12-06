# Atributos personalizados

Las empresas pueden definir campos propios para clientes, productos y proveedores desde **Empresa → Atributos personalizados**. La configuración requiere `company.manage`; los valores se editan con los permisos normales de cada registro.

## Tipos disponibles

- Texto, hasta 2,000 caracteres.
- Número decimal.
- Fecha ISO.
- Sí o no.
- Selección con entre 2 y 30 opciones únicas.

Los campos obligatorios se validan en el servicio de aplicación y en la persistencia antes de guardar. Cada valor se vincula a la definición y al tipo/identificador del registro dentro de la empresa. Las revisiones optimistas detectan cambios concurrentes. El catálogo se desactiva de forma lógica: los valores históricos se conservan y reaparecen al reactivar el atributo.

## Integración actual

- CRM: perfil del cliente.
- Productos: formulario de edición de un producto existente.
- Proveedores: formulario de edición de un proveedor existente.

Los campos se crean primero y se completan en los formularios de registros existentes. Los atributos no se trasladan automáticamente a las líneas de venta, documentos históricos ni búsquedas; esos datos se mantienen como snapshots de sus módulos. Las definiciones/valores usan tablas separadas, no columnas dinámicas ni SQL generado con nombres de campos.

Los valores de texto y los GUID quedan redactados por la política transversal de auditoría. La suite de integración MySQL verifica persistencia, obligatoriedad y aislamiento entre empresas/registros cuando está configurada `OJUNNYSYS_TEST_CONNECTION`; la prueba de este entorno puede omitirse si no hay MySQL aislado disponible.
