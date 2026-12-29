# Cierre de la iteración: reclutamiento, cooperativas y reportería

Fecha: 28 de diciembre de 2026 (Santo Domingo).
Base del candidato: `bb50627ca29dd78a5a6919d41b9eb2c010862a15`.

## Implementación

| Área | Resultado |
|---|---|
| Reclutamiento | Solicitudes con aprobación del responsable y segunda aprobación de RRHH por una persona distinta. Perfil de puesto con objetivo/competencias, ficha privada imprimible, versión inicial del flujo aprobado al crear la vacante y auditoría. Las solicitudes históricas conservan su regla anterior. |
| Cooperativas | Afiliación a clientes existentes, cuentas de ahorro por moneda, cuentas bancarias protegidas y enmascaradas, depósitos/retiros con doble autorización, idempotencia, revisión/concurrencia, estado de cuenta, búsqueda y paginación de servidor y solicitudes de préstamo. Libro auxiliar; no mueve fondos ni genera asientos. |
| Reportería | Estado del documento compatible con ventas y notas de crédito, anticipos aplicados diferenciados de cobros y saldo actual conciliado. Misma fuente de datos para página y CSV. |
| Seguridad | Corregido error HTTP 500 con certificado configurado para Data Protection: la instancia del certificado permanece válida durante el ciclo de generación/rotación de claves. Se comprobó cifrado y apertura de datos tras recrear el host. |

## Evidencia ejecutada

- **359 pruebas .NET aprobadas:** 192 dominio, 51 aplicación, 84 infraestructura/MySQL y 32 web. Una prueba opcional de PFX externo omitida; ninguna falla en las ejecuciones finales correspondientes.
- **64 escenarios Playwright:** 63 aprobaron en el primer intento, uno aprobó en el reintento de CI. Se corrigió el orden de espera del shell WASM en ese escenario (sin modificar lógica del producto), y se repitió 3 veces sin reintentos automáticos: 3/3 aprobados.
- Instancia MySQL 8.4.3 aislada, datos sintéticos: 139 migraciones desde cero, incluida la aprobación escalonada y el libro auxiliar de cooperativas. Consistencia entre modelo EF y snapshot comprobada; generación de SQL idempotente verificada.
- Reclutamiento: prueba de navegador con responsable invitado por correo local simulado, primera aprobación sin vacante, rechazo de autoaprobación final, segunda aprobación por RRHH, ficha con perfil y PDF, revisión móvil. Integración MySQL verificó concurrencia de aprobación, herencia del flujo, auditoría y aislamiento.
- Cooperativas: prueba de navegador de afiliación, búsqueda y selección, cuenta, borrador, rechazo de autoaprobación, cuenta bancaria enmascarada, solicitud de préstamo y diseño móvil. MySQL verificó confirmación independiente, saldo, retiro concurrente, revocación de permiso mientras espera el bloqueo, idempotencia y aislamiento. La consulta original que ordenaba después de proyectar el DTO fue corregida para ejecutar en SQL.
- Reporte: prueba MySQL con factura por 100 y anticipo aplicado por 60; saldo de 40 y cobro nuevo de 0, sin alterar las ventas netas. Página y CSV aprobados por navegador.
- Cifrado: certificado/clave de prueba, protección y recuperación tras reconstruir el host y respuesta HTTP 200 en login; SMTP capturado localmente sin entrega externa.
- Publicación Release local: generada sin errores, sin material de claves privado en el paquete. Inicio del artefacto publicado HTTP 200 y prueba de shell/POS WASM optimizado a 390/1440 px aprobada sin reintentos (1/1).

Se usaron únicamente datos sintéticos; las pruebas no certifican recuperación ante pérdida eléctrica, ni constituyen certificación fiscal/comercial. No se migró, publicó ni desplegó producción.

## Pendientes para cierre comercial completo

Estos límites no deben ocultarse detrás de una compilación exitosa:

1. Cooperativas: políticas configurables aprobadas de tasa, cuotas, mora, amortización, desembolso, reversión, nómina, conciliación y cuentas contables. Formato de exportación regulatoria/tercero pendiente de especificación verificable; creación automática de centros de costo no implementada. La revalidación bajo bloqueo está probada; el protocolo global de revocación instantánea de permisos después de ese último chequeo requiere revisión transversal.
2. Reclutamiento: publicación externa, formulario público, consentimiento y evaluación estructurada deben integrarse con autorización y reglas de protección de datos; no se habilita puntuación/decisión automática. El perfil actual es una copia por vacante, no una maestra compartida de puestos.
3. Otros módulos: conservar la matriz de cierre y resolver, según los contratos del negocio, precios manuales, contabilización/depreciación aprobada, valuación histórica del Kardex, retención/borrado de adjuntos, POS realmente offline, operación fiscal DGII/e-CF, pasarela, impresión física, hosting y observabilidad. Los flujos actuales han pasado las pruebas automatizadas indicadas; este informe no afirma cobertura por cada opción de producción.

## Gate de entrega

Candidato local con pruebas automatizadas aprobadas del alcance implementado. Revisión y autorización de publicación separadas del despliegue comercial; mantener pagos, fiscalización y efectos contables no aprobados desactivados.
