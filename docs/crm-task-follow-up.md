# Seguimiento de tareas CRM

La pantalla `/app/crm` permite editar el asunto, los detalles, el vencimiento y el responsable de una tarea pendiente. Se puede quitar tanto la fecha como la asignación. El cliente, la oportunidad vinculada, el autor y la fecha original se conservan.

El servicio reutilizable `CrmService.UpdateTaskAsync` y `PUT /api/v1/crm/activities/{id}/task` aplican el mismo flujo. La API requiere el permiso `CrmWrite`; el repositorio verifica el acceso a la empresa y que el responsable esté activo y pertenezca a ella. Las notas y las tareas completadas no se reprograman.

`ExpectedVersion` se obtiene de `EditVersion` en la actividad consultada. Es una huella SHA-256 de sus campos editables y su estado de cierre. La lectura, comprobación y escritura se realizan dentro de una transacción serializable. Un formulario desactualizado recibe un conflicto HTTP 409 y debe abrirse de nuevo. La huella evita depender de la precisión de segundos de las fechas históricas MySQL. Los cambios conservan la auditoría normal de entidades de la aplicación.

Verificación: pruebas de dominio, integración MySQL con cambios obsoletos/aislamiento/responsables ajenos/cierre y recorrido de navegador con edición, vencimiento, persistencia y cierre.
