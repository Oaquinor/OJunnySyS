# Cooperativa: afiliación y libro auxiliar

## Alcance operativo

- Afiliación de un cliente activo de la misma empresa. El cliente sigue siendo la fuente de su identidad y contacto; no se duplica su ficha. Código único por empresa y una afiliación por cliente.
- Patrono declarativo opcional y enlace opcional a un centro de costo existente y activo. No se crean cuentas contables ni centros de costo automáticamente.
- Cuentas de ahorro con saldo inicial cero y moneda explícita. No hay conversión ni agregación de monedas distintas.
- Cuentas bancarias del afiliado protegidas con ASP.NET Core Data Protection y propósito por empresa. La lectura solo expone los últimos cuatro caracteres. No se realizan transferencias.
- Depósitos y retiros en borrador con fecha e identificador de reintento. El borrador no afecta el saldo.
- Confirmación por otra persona autorizada, referencia de soporte obligatoria, control de revisión y saldo insuficiente. El movimiento y el saldo se guardan en una transacción y se conserva auditoría con el usuario activo.
- Cancelación solo de borradores de ahorro; no se editan ni borran movimientos confirmados. Una corrección requiere un nuevo documento de contrapartida identificado y aprobado; no existe reverso automático.
- Estado de cuenta con movimientos confirmados, leído en una transacción consistente.
- Solicitudes de préstamo con principal y moneda declarados: borrador, envío a revisión, cancelación pendiente y dictamen interno favorable o no favorable. Solo otra persona autorizada puede registrar el dictamen, con motivo y referencia del soporte obligatorios; el dictamen final permanece inmutable. No representa una deuda, autorización de contrato ni desembolso.

## Acceso

La entrada es `/app/cooperative` en el lanzador de módulos. La API está en `/api/v1/cooperative`.

Permisos nuevos: `cooperative.read`, `cooperative.manage` y `cooperative.confirm` y `cooperative.loan.review`. Solo el rol Administrador los recibe inicialmente. Un rol personalizado necesita consulta y el permiso de la operación. La autorización se comprueba nuevamente en la base de datos en cada operación: no depende únicamente de los permisos que tenga cargados el navegador.

Las relaciones usan claves compuestas por empresa. Las cuentas, afiliados y movimientos no son accesibles desde otra empresa. La confirmación propia está prohibida incluso para un administrador.

## Persistencia y despliegue

La migración `CooperativeLedger` agrega cinco tablas y sus índices/relaciones, sin alterar tablas funcionales existentes. Las lecturas y escrituras continúan usando el `StoreDbContext` y la auditoría de OJunnySyS. El despliegue debe conservar el anillo de claves de Data Protection que utiliza la aplicación; perder las claves impediría recuperar las cuentas bancarias protegidas.

No se aplica la migración a producción como parte de la creación del módulo. Debe pasar las validaciones de migración, permisos, interfaz y concurrencia del candidato integrado antes de desplegar.

## Límites explícitos

Confirmar ahorro solo afecta este libro auxiliar, no mueve fondos, no concilia un banco, no altera caja y no genera asientos. Debe existir un soporte externo real antes de confirmarlo. El componente no calcula intereses, mora, plazos ni cuotas de préstamos, no desembolsa, no descuenta nómina y no emite archivos para terceros. Esas operaciones requieren políticas, cuentas, formatos y autorización verificados; no se han inventado valores por defecto.

La pantalla tiene búsqueda en servidor y páginas de 100 registros por apartado. Los selectores de clientes, afiliados, cuentas y centros de costo tienen búsqueda y páginas de 25 resultados. Cambiar búsqueda o página conserva la opción elegida. El estado de cuenta no oculta movimientos confirmados.

Las cuentas bancarias no se exportan ni se devuelven completas desde la API. El registro de una cuenta no constituye una validación de titularidad o elegibilidad bancaria.

La confirmación vuelve a validar acceso y permiso después de adquirir el bloqueo del libro, con aislamiento ReadCommitted. La administración global de roles no usa ese mismo bloqueo: una revocación que se confirme después de esta última comprobación aún puede coincidir con una confirmación en curso. Cerrar esa ventana requiere un protocolo compartido de autorización/bloqueo revisado para todos los módulos; no se presenta aquí como una garantía absoluta.

La migración de dictamen agrega cuatro columnas nullable a solicitudes existentes. El actor se fija en servidor y se registra con la fecha UTC, motivo y soporte textual; el cambio no modifica ahorro, saldo bancario, caja ni asientos. El actor de creación no puede dictaminar su solicitud; el permiso de confirmar ahorro no concede el de dictaminar. No se inventan tasas, plazos ni reglas de crédito.
