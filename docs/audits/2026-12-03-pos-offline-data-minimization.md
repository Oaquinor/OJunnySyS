# POS offline: minimización de datos del borrador

## Hallazgo

Los borradores locales ordinarios serializaban el cliente, vendedor, condición de crédito, vencimiento y distribución de pagos. Esos datos no son necesarios para retomar una orden de artículos y contradicen el límite de almacenamiento de la ADR 0002.

## Causa raíz

El contrato `OfflineDraft` reutilizaba el contexto completo del checkout para simplificar la recuperación del formulario. El cifrado en IndexedDB protegía el contenido, pero no justificaba conservar esa información dentro de un borrador.

## Corrección

- El contrato ordinario ahora conserva solo terminal, líneas con instantáneas para comparar el catálogo, lista de precios y tasa de referencia.
- Al retomar se vuelve a elegir cliente, vendedor, venta contado/crédito y medio de pago.
- El cliente elimina esos campos al guardar y sanitiza/re cifra registros previos al leerlos, incluyendo la migración del registro agregado legado.
- Un payload `pendingCheckout` solo se conserva cuando el checkout ya se envió y la respuesta es incierta; es necesario para repetir la misma clave idempotente sin crear un doble cobro.
- Se documentó la excepción en la ADR 0002.

## Validación

`dotnet build OJunnySyS.slnx -c Release --no-restore`: compilación correcta, 0 advertencias y 0 errores.

`npm run test:e2e -- --grep "cola POS cifrada"`: aprobado. Verifica aislamiento entre usuarios, guardados de dos pestañas, cifrado, eliminación y que el borrador recuperado no exponga los campos transitorios, mientras el checkout incierto conserva su payload.

## Estado

Corregida esta exposición innecesaria. La venta nueva completamente offline sigue pendiente según la ADR: no se registra ni se presenta como completada sin confirmación del servidor.
