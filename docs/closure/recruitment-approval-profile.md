# Reclutamiento: aprobación escalonada y perfil aprobado

## Comportamiento

- Las nuevas solicitudes de personal conservan motivo, responsable, fecha objetivo opcional y posiciones/plazas.
- El responsable asignado autoriza la necesidad. La solicitud continúa pendiente, sin crear una vacante.
- Una segunda persona con permiso de contratación aprueba en RRHH y abre la vacante. Aunque una persona tenga ambos permisos, no puede aprobar ambos pasos.
- Cambiar al responsable invalida su aprobación anterior; ajustar solo la fecha objetivo la conserva. La UI explica cuándo se requiere nueva autorización.
- El rechazo motivado de RRHH no crea vacante. Las decisiones cerradas no admiten reintentos que dupliquen plazas.
- La aprobación usa una transacción y bloqueo de la solicitud. Las autorizaciones se comprueban de nuevo después del bloqueo y por empresa.
- Al aprobar una nueva solicitud escalonada se registra la versión 1 del flujo con sus reglas aprobadas en la misma transacción. Las candidaturas posteriores adoptan esa versión. Las solicitudes históricas conservan su versión y comportamiento anteriores.
- Los registros históricos conservan su contrato original de aprobación única. La apertura directa por un usuario autorizado ya existente se mantiene como flujo distinto; no representa una solicitud escalonada.

## Perfil y ficha

Cada posición de una solicitud y cada vacante de apertura directa admiten un objetivo y hasta veinte competencias distintas con nivel Básico, Intermedio o Avanzado. Estos niveles describen el puesto: no son una evaluación automática de personas.

La vacante conserva una copia del perfil aprobado, aunque posteriormente se reutilicen o cambien los datos del formulario. Esta entrega no crea una nueva maestra compartida de posiciones ni altera puestos históricos.

La ficha `/app/hr/recruitment/vacancies/{id}/print` exige acceso a Reclutamiento y consulta únicamente la vacante de la empresa activa. Muestra objetivo, competencias y cupo disponible, sin candidatos ni expedientes. Usa el mecanismo existente de impresión del proyecto para imprimir o guardar PDF.

## Compatibilidad y datos

La migración aditiva `StaffingSequentialApproval` incorpora metadatos de aprobación y perfil. Primero añade campos de perfil anulables, rellena los registros históricos con objetivo vacío y competencias vacías y finalmente exige valores no nulos. No elimina tablas, columnas, vacantes ni candidaturas.

Los cambios quedan en la auditoría estándar del proyecto, con actor y fecha. Los textos y UUID sensibles siguen la política existente de redacción de valores en auditoría. No se ejecuta nómina, no se publican datos ni se envían correos.

## Pruebas

- Dominio: separación de aprobadores, responsable correcto, motivo obligatorio sin mutación, reintento, rechazo, reasignación y compatibilidad histórica.
- Perfil: normalización, rechazo de duplicados/niveles inválidos/límites y copia independiente al aprobar.
- Integración MySQL: permisos reales, empresa ajena, primera autorización sin permiso de contratación, concurrencia de dos aprobaciones finales, una vacante persistida, auditoría, perfil y lectura privada.
- Interfaz: validar desde Solicitudes de personal hasta apertura de vacante y ficha; contrastar escritorio/móvil y lector sin escritura.

Los resultados ejecutados y sus limitaciones se registran en el informe de entrega; una prueba no ejecutada no equivale a aprobación.

## Límites explícitos

Se conserva la contratación a borrador, sin alta automática en nómina. No se habilitan formularios públicos, Google Forms ni envíos externos sin configuración y revisión de privacidad. Tampoco se inventan reglas de selección, puntuaciones psicométricas, presupuesto o salarios. El flujo versionado y las evidencias privadas existentes permanecen separados de esta mejora.
