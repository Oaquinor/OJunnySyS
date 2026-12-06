# Recepción de documentos fiscales DGII

OJunnySyS expone los servicios públicos que requiere el directorio de emisores electrónicos:

- `POST /fe/recepcion/api/ecf` recibe un e-CF firmado como `multipart/form-data`, en el campo `xml`, y devuelve un ARECF firmado.
- `POST /fe/aprobacioncomercial/api/ecf` recibe un ACECF firmado y devuelve HTTP 200 cuando se conserva correctamente.

Ambos servicios limitan el cuerpo de la solicitud a 2.2 MB y el XML a 2 MB. Se valida el XSD oficial incluido en el proyecto, la firma XMLDSIG SHA-256, el certificado del firmante, su RNC y la cadena de confianza configurada. Los documentos se enrutan por RNC receptor y se guardan asociados al tenant; la huella SHA-256 evita guardar dos veces el mismo envío. Una aprobación comercial debe coincidir con un e-CF firmado emitido por ese tenant al comprador indicado.

El módulo **Compras → Buzón de e-CF** muestra los mensajes recibidos y permite descargar el XML firmado y el ARECF asociado. El buzón conserva también los ACECF recibidos por el endpoint del emisor; cada archivo queda aislado por tenant.

## Confianza de certificados

La configuración inicial de `appsettings.json` deja `TrustedRootCertificatesPem` vacío. En ese estado la recepción rechaza solicitudes y no acepta certificados arbitrarios. Antes de anunciar los endpoints a DGII, configura los certificados raíz públicos de DGII obtenidos por un canal oficial en:

```json
{
  "ElectronicFiscal": {
    "Inbound": {
      "TrustedRootCertificatesPem": [
        "-----BEGIN CERTIFICATE-----\n...certificado raíz DGII...\n-----END CERTIFICATE-----"
      ],
      "CheckRevocationOnline": true
    }
  }
}
```

En despliegues, inyecta esta configuración mediante el proveedor de secretos de la plataforma. No guardes certificados privados aquí: solo se admiten certificados raíz públicos con `BasicConstraints` de CA. La validación de revocación en línea usa hasta cinco segundos por cadena.

El tenant receptor debe tener su perfil fiscal y PFX vigente con clave privada, y el RNC contenido en el certificado debe coincidir con el RNC de empresa. El ARECF se firma con ese PFX y se conserva con el XML recibido. Para ACECF se guarda la respuesta relacionada con el e-CF emitido.

La especificación DGII permite que el header Bearer sea condicional a la autenticación declarada en el registro de servicios. OJunnySyS no declara autenticación para estos callbacks; por ello no exige un token en estas rutas. En producción deben publicarse detrás de HTTPS y registrarse en el directorio DGII una vez superadas las pruebas oficiales.

La tabla `ReceivedElectronicFiscalDocuments` requiere aplicar la migración `DgiiIncomingFiscalDocuments` seguida de `DgiiIncomingApprovalLink`.
