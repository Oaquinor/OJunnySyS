# Reclutamiento · contraste funcional OM-009

Referencia local aportada por el usuario. Inspección de nombres y etiquetas de diseñador, sin ejecutar el ZIP. No se ha observado una transacción de ese sistema. El inventario de cinco formularios y nueve entidades se conserva en ../selection-proof/inventario.csv. No se trasladaron código, datos ni recursos gráficos.

| Referencia | OJunnySyS en QA | Diferencia y aceptación pendiente |
|---|---|---|
| Solicitudes de personal | Vacante, puesto, plazas y cupo cubierto | Solicitud previa con motivo, fecha requerida, responsable, varias posiciones y autorización antes de crear vacantes. Probar aprobación parcial, rechazo motivado y reintento sin duplicar plazas. |
| Flujos | Etapas fijas, historial, agenda, descarte, evaluación humana, oferta y borrador | Versionar definiciones por empresa y puesto, orden, objetivos en días y condiciones documentales. Separar al configurador del evaluador. No establecer umbrales sin configuración. |
| Actualizar flujo | No integrado | Previsualizar diferencias y mapear etapas vigentes. Conservar versión anterior para postulaciones en curso salvo reubicación confirmada y auditada. |
| Expediente | Contacto, historial, entrevista y evaluación en texto, oferta y descarte | Requisitos estructurados, evidencias privadas con autorización por descarga, respuestas, fecha, evaluador, comentario y resultado por requisito. Evitar decisión automática. La duración de cada etapa cerrada se calcula entre eventos consecutivos y se presenta en el expediente. |
| Tablero | Seguimiento transversal por candidato, puesto, estado, etapa y tiempo actual. Entrevistador de la cita vigente y acceso al expediente. Reporte previo separado. | Falta propietario de solicitud, fecha objetivo, vencimiento y alertas. El entrevistador no sustituye al responsable. No inferir retraso por tiempo transcurrido sin regla. |

Prioridad siguiente: solicitud y responsable antes de calcular vencimientos. Después, versión de flujo, requisitos y comprobación de evidencias. Mantener permisos por empresa y el requisito hr.hire para contratar. Sin nómina ni comunicaciones externas.

## Evidencia
La ruta /app/hr/recruitment conserva la política RecruitmentRead y usa el mismo RecruitmentBoard cargado por el repositorio. No hay migración. El tablero pagina en memoria, seis por página, con procesos activos primero en la vista inicial. Ordena por citas por registrar y luego antigüedad. Los días son períodos completos de 24 horas desde el evento de etapa, calculados al cargar o actualizar. No se trata de días laborables. No prueba escalabilidad para grandes volúmenes.

QA local selection-5346, base receipt-5345, MySQL 3329 OJunnySyS_Selection5346. Compilación Release 0 errores/avisos. playwright test selection.spec.js -c selection.config.js --workers=1 desde la carpeta superior con REPORT_PROOF apuntando a selection-proof. 4/4 (20,3 s). Administración 1366 y gerencia 390, filtros, vacío, reset, teclado, foco e historial. Segunda empresa sin resultados y cajero denegado. MySQL confirmó 6 candidaturas y 27 eventos (21 intervalos de 0 a 67 segundos). No se comprobaron duraciones de varios días, citas vencidas ni paginación superior a seis. Parche de fuentes selection-proof/selection.patch verificado con git apply --check y -R --check frente a las dos copias. Sin publicación.
