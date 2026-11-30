# Preparación de versión y migraciones

El workflow `.github/workflows/ci.yml` compila y prueba la solución contra MySQL 8.4, ejecuta pruebas de navegador, genera un script MySQL idempotente y publica la aplicación web. Los artefactos `ojunnysys-release-inputs` contienen el build publicable y `mysql-migrations.sql`; CI no aplica cambios a una base productiva.

## Despliegue controlado

1. Integrar el cambio en `main` únicamente después de CI exitoso y revisar el diff de migraciones.
2. Descargar el artefacto de ese commit exacto y conservar su identificador. Comparar la migración generada con la versión del código; no reutilizar un artefacto de otro SHA.
3. Preparar la cuenta MySQL de despliegue con los permisos requeridos. La aplicación de producción mantiene `Database:ApplyMigrationsOnStartup=false`; la migración corre como paso explícito antes de reiniciar la aplicación.
4. Crear y verificar un respaldo cifrado usando `docs/operations/mysql-backup-restore.md`. Confirmar que la clave de recuperación está disponible en custodia independiente.
5. Probar el script de migración en una restauración reciente del esquema productivo y revisar cambios de datos, bloqueos, índices y duración.
6. En una ventana de mantenimiento, pausar escrituras, aplicar el script versionado con el cliente `mysql`, revisar el código de salida y confirmar `__EFMigrationsHistory` y los chequeos de salud.
7. Publicar el build del mismo commit, iniciar la aplicación y verificar login, empresa, POS, reportes y logs. Reactivar tráfico solo al completar las verificaciones.

El script idempotente permite reanudar una ejecución que ya aplicó algunas migraciones completas. No convierte una migración parcialmente fallida en transaccional: MySQL puede confirmar DDL antes del error. Detener el despliegue, investigar el estado real del esquema y preparar una migración correctiva revisada.

## Recuperación

No ejecutar automáticamente un script `Down` en producción. Puede perder datos o no revertir DDL de MySQL. Ante una migración fallida, mantener escrituras pausadas, conservar logs y revisar el esquema antes de decidir. Preferir una migración correctiva hacia adelante. Si se requiere volver a la versión anterior, restaurar el respaldo cifrado a un esquema nuevo, validar los datos y cambiar la configuración/conexión de la aplicación de forma controlada. Mantener el esquema fallido intacto hasta completar análisis y preservar evidencia.

El repositorio no tiene aún un proveedor de producción ni un ambiente GitHub configurado para despliegue automático; por eso el pipeline entrega artefactos revisables y no inventa credenciales ni publica sobre un hosting no definido.
