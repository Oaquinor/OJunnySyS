# Checkout alojado de CardNET

El adaptador `ICardNetHostedCheckoutGateway` implementa la creación y consulta servidor a servidor de sesiones del checkout alojado de CardNET. OJunnySyS no recibe ni conserva número de tarjeta, fecha de expiración ni CVV.

La integración permanece **desactivada por defecto**. Configura `CARDNET__ENABLED=true`, `CARDNET__ENVIRONMENT=Certification` y los valores de comercio, terminal, categoría y nombre asignados por CardNET. Producción requiere `CARDNET__ENVIRONMENT=Production` y una URL pública HTTPS para los retornos. No se incluyen credenciales reales en el repositorio.

Los hosts del proveedor están fijados en código para evitar que una configuración apunte la credencial de sesión a otro dominio: `labservicios.cardnet.com.do` en certificación y `ecommerce.cardnet.com.do` en producción. QA permite retornos HTTP solo a `localhost`; producción exige HTTPS. Solo se aceptan DOP y USD y se validan longitudes, importes e identificadores antes de enviar la solicitud.

CardNET documenta el retorno del comprador y la consulta del resultado de la sesión por API dentro de los 30 minutos. El retorno por sí solo no confirma un pago. La página de suscripciones todavía debe persistir la sesión protegida, consultar el resultado, comparar orden/transacción/códigos y activar la suscripción transaccionalmente. Las guías públicas consultadas no describen webhooks firmados; por eso el flujo previsto es volver a consultar CardNET desde el servidor, sin confiar en parámetros del navegador.

```text
CardNet__Enabled=false
CardNet__Environment=Certification
CardNet__MerchantNumber=
CardNet__MerchantTerminal=
CardNet__AcquiringInstitutionCode=349
CardNet__MerchantType=
CardNet__MerchantName=
```

La implementación del adaptador se prueba con respuestas HTTP simuladas; no se ejecutan cargos reales ni se considera una autorización de producción.
