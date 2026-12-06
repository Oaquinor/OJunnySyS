using System.Net.Http.Headers;
using System.Globalization;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Security.Cryptography.Xml;
using System.Text;
using System.Text.Json;
using System.Xml;
using OJunnySyS.Application.Abstractions;
using OJunnySyS.Domain.Common;
using OJunnySyS.Domain.Fiscal;
using OJunnySyS.Infrastructure.Fiscal;

namespace OJunnySyS.Infrastructure.Persistence;

public sealed class DgiiElectronicInvoicingGateway(HttpClient httpClient, DgiiElectronicFiscalXmlValidator xmlValidator) : IDgiiElectronicInvoicingGateway
{
    private const string DgiiHost = "https://ecf.dgii.gov.do";

    public async Task<DateTimeOffset> AuthenticateAsync(DgiiEnvironment environment, X509Certificate2 certificate,
        CancellationToken cancellationToken = default)
        => (await AuthenticateWithTokenAsync(environment, certificate, cancellationToken)).ExpiresAtUtc;

    public string SignXml(string documentType, string xml, X509Certificate2 certificate)
    {
        ArgumentNullException.ThrowIfNull(certificate);
        if (string.IsNullOrWhiteSpace(xml) || xml.Length > 2_000_000) throw new DomainException("El XML a firmar está vacío o supera 2 MB.");
        xmlValidator.ValidateElectronicFiscalXml(documentType, xml, allowUnsignedDocument: true);
        var signedXml = SignXmlPayload(xml, certificate);
        xmlValidator.ValidateElectronicFiscalXml(documentType, signedXml);
        return signedXml;
    }

    public async Task<DgiiSubmissionResponse> SubmitAsync(DgiiEnvironment environment, X509Certificate2 certificate,
        string signedXml, CancellationToken cancellationToken = default, bool consumerInvoiceSummary = false)
    {
        if (string.IsNullOrWhiteSpace(signedXml) || signedXml.Length > 2_000_000)
            throw new DomainException("El XML firmado está vacío o supera 2 MB.");
        var xmlDocument = LoadSafeXml(signedXml, 2_000_000);
        var isRfce = xmlDocument.DocumentElement?.LocalName == "RFCE";
        if (isRfce != consumerInvoiceSummary)
            throw new DomainException("El tipo del XML firmado no coincide con la ruta de recepción DGII seleccionada.");
        var documentType = isRfce ? "RFCE32" : ReadXmlValue(xmlDocument, "TipoeCF");
        if (string.IsNullOrWhiteSpace(documentType)) throw new DomainException("No se pudo determinar el tipo del comprobante firmado.");
        xmlValidator.ValidateElectronicFiscalXml(documentType, signedXml);
        var (token, _) = await AuthenticateWithTokenAsync(environment, certificate, cancellationToken);
        var environmentPath = EnvironmentPath(environment);

        using var multipart = new MultipartFormDataContent();
        var xmlContent = new ByteArrayContent(Encoding.UTF8.GetBytes(signedXml));
        xmlContent.Headers.ContentType = new MediaTypeHeaderValue("application/xml");
        multipart.Add(xmlContent, "xml", isRfce ? "RFCE.xml" : "e-CF.xml");
        var host = isRfce ? "https://fc.dgii.gov.do" : DgiiHost;
        var receivePath = isRfce ? $"{environmentPath}/recepcionfc/api/recepcion/ecf" : $"{environmentPath}/recepcion/api/FacturasElectronicas";
        using var request = new HttpRequestMessage(HttpMethod.Post, $"{host}/{receivePath}")
        {
            Content = multipart
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        using var response = await httpClient.SendAsync(request, cancellationToken);
        var payload = await response.Content.ReadAsStringAsync(cancellationToken);
        if (isRfce)
        {
            if (!response.IsSuccessStatusCode)
                return new(null, ((int)response.StatusCode).ToString(CultureInfo.InvariantCulture), ReadFields(payload, "codigo", "codigo", "mensaje").Message)
                    { Status = "Error" };
            var rfce = ReadRfceResponse(payload);
            return rfce;
        }
        var (trackId, code, message) = ReadFields(payload, "trackId", "error", "mensaje");
        if (!response.IsSuccessStatusCode && string.IsNullOrWhiteSpace(message))
            message = $"DGII respondió HTTP {(int)response.StatusCode}.";
        if (response.IsSuccessStatusCode && string.IsNullOrWhiteSpace(trackId) && string.IsNullOrWhiteSpace(message))
            message = "DGII no devolvió un TrackId de recepción.";
        return new(trackId, code, message);
    }

    public async Task<DgiiSubmissionResponse> SubmitApprovalCommercialAsync(DgiiEnvironment environment,
        X509Certificate2 certificate, string signedXml, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(signedXml) || signedXml.Length > 2_000_000)
            throw new DomainException("El XML ACECF firmado está vacío o supera 2 MB.");
        var document = LoadSafeXml(signedXml, 2_000_000);
        if (!string.Equals(document.DocumentElement?.LocalName, "ACECF", StringComparison.Ordinal))
            throw new DomainException("El envío al servicio de aprobación comercial requiere un XML ACECF.");
        if (!document.GetElementsByTagName("Signature", SignedXml.XmlDsigNamespaceUrl).OfType<XmlElement>().Any())
            throw new DomainException("El XML ACECF debe estar firmado antes de transmitirlo.");
        xmlValidator.ValidateElectronicFiscalXml("ACECF", signedXml);

        var (token, _) = await AuthenticateWithTokenAsync(environment, certificate, cancellationToken);
        var environmentPath = EnvironmentPath(environment);
        using var multipart = new MultipartFormDataContent();
        var xmlContent = new ByteArrayContent(Encoding.UTF8.GetBytes(signedXml));
        xmlContent.Headers.ContentType = new MediaTypeHeaderValue("text/xml");
        multipart.Add(xmlContent, "xml", "ACECF.xml");
        using var request = new HttpRequestMessage(HttpMethod.Post,
            $"{DgiiHost}/{environmentPath}/aprobacioncomercial/api/aprobacioncomercial") { Content = multipart };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        using var response = await httpClient.SendAsync(request, cancellationToken);
        var payload = await response.Content.ReadAsStringAsync(cancellationToken);
        var result = ReadApprovalCommercialResponse(payload);
        var message = result.Message;
        if (!response.IsSuccessStatusCode && string.IsNullOrWhiteSpace(message))
            message = $"DGII respondió HTTP {(int)response.StatusCode} al validar la aprobación comercial.";
        if (response.IsSuccessStatusCode && string.IsNullOrWhiteSpace(result.Status))
            message ??= "DGII no devolvió un estado de aprobación comercial.";
        return new(null, result.Code, message) { Status = result.Status };
    }

    private static DgiiSubmissionResponse ReadRfceResponse(string payload)
    {
        try
        {
            using var json = JsonDocument.Parse(payload);
            var root = json.RootElement;
            var messages = root.TryGetProperty("mensajes", out var values) && values.ValueKind == JsonValueKind.Array
                ? string.Join("; ", values.EnumerateArray().Select(item => GetScalar(item, "valor")).Where(value => !string.IsNullOrWhiteSpace(value)))
                : null;
            var sequenceUsed = GetScalar(root, "secuenciaUtilizada");
            return new(null, GetScalar(root, "codigo"), string.IsNullOrWhiteSpace(messages) ? GetScalar(root, "estado") : messages)
            {
                Status = GetScalar(root, "estado"),
                ElectronicNcf = GetScalar(root, "encf"),
                SequenceUsed = bool.TryParse(sequenceUsed, out var used) ? used : null
            };
        }
        catch (JsonException)
        {
            var document = LoadSafeXml(payload, 100_000);
            return new(null, ReadXmlValue(document, "codigo"), ReadXmlValue(document, "estado"))
            {
                Status = ReadXmlValue(document, "estado"),
                ElectronicNcf = ReadXmlValue(document, "encf"),
                SequenceUsed = bool.TryParse(ReadXmlValue(document, "secuenciaUtilizada"), out var used) ? used : null
            };
        }
    }

    public async Task<DgiiTrackStatusResponse> QueryTrackIdAsync(DgiiEnvironment environment,
        X509Certificate2 certificate, string trackId, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(trackId) || trackId.Length > 120) throw new DomainException("El TrackId no es válido.");
        var (token, _) = await AuthenticateWithTokenAsync(environment, certificate, cancellationToken);
        var environmentPath = EnvironmentPath(environment);
        var path = $"{DgiiHost}/{environmentPath}/consultarresultado/api/consultas/estado?trackid={Uri.EscapeDataString(trackId)}";
        using var request = new HttpRequestMessage(HttpMethod.Get, path);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        using var response = await httpClient.SendAsync(request, cancellationToken);
        var payload = await response.Content.ReadAsStringAsync(cancellationToken);
        var (returnedTrackId, code, status, message, issuerRnc, electronicNcf, sequenceUsed) = ReadTrackStatus(payload);
        if (!response.IsSuccessStatusCode && string.IsNullOrWhiteSpace(message))
            message = $"DGII respondió HTTP {(int)response.StatusCode} al consultar el TrackId.";
        return new(returnedTrackId ?? trackId, code, status, message, issuerRnc, electronicNcf, sequenceUsed);
    }

    public async Task<IReadOnlyList<DgiiTrackReference>> QueryTrackIdsAsync(DgiiEnvironment environment,
        X509Certificate2 certificate, string issuerRnc, string electronicNcf, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(issuerRnc) || issuerRnc.Length > 20 || string.IsNullOrWhiteSpace(electronicNcf) || electronicNcf.Length > 20)
            throw new DomainException("El RNC emisor o el e-NCF no son válidos para recuperar TrackIds.");
        var (token, _) = await AuthenticateWithTokenAsync(environment, certificate, cancellationToken);
        var environmentPath = EnvironmentPath(environment);
        var path = $"{DgiiHost}/{environmentPath}/consultatrackids/api/trackids/consulta?rncemisor={Uri.EscapeDataString(issuerRnc)}&encf={Uri.EscapeDataString(electronicNcf)}";
        using var request = new HttpRequestMessage(HttpMethod.Get, path);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        using var response = await httpClient.SendAsync(request, cancellationToken);
        var payload = await response.Content.ReadAsStringAsync(cancellationToken);
        if (!response.IsSuccessStatusCode)
            throw new DomainException($"DGII respondió HTTP {(int)response.StatusCode} al buscar el TrackId. El documento no se retransmitió.");
        return ReadTrackReferences(payload);
    }

    private async Task<(string Token, DateTimeOffset ExpiresAtUtc)> AuthenticateWithTokenAsync(DgiiEnvironment environment,
        X509Certificate2 certificate, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(certificate);
        var environmentPath = EnvironmentPath(environment);
        using var seedResponse = await httpClient.GetAsync($"{DgiiHost}/{environmentPath}/autenticacion/api/autenticacion/semilla", cancellationToken);
        seedResponse.EnsureSuccessStatusCode();
        var seedXml = await seedResponse.Content.ReadAsStringAsync(cancellationToken);
        var signedSeed = SignXmlPayload(seedXml, certificate);

        using var multipart = new MultipartFormDataContent();
        var xmlContent = new ByteArrayContent(Encoding.UTF8.GetBytes(signedSeed));
        xmlContent.Headers.ContentType = new MediaTypeHeaderValue("application/xml");
        multipart.Add(xmlContent, "xml", "semilla.xml");
        using var request = new HttpRequestMessage(HttpMethod.Post,
            $"{DgiiHost}/{environmentPath}/autenticacion/api/autenticacion/validarsemilla") { Content = multipart };
        using var validationResponse = await httpClient.SendAsync(request, cancellationToken);
        var payload = await validationResponse.Content.ReadAsStringAsync(cancellationToken);
        if (!validationResponse.IsSuccessStatusCode)
            throw new DomainException($"La DGII rechazó la autenticación del certificado (HTTP {(int)validationResponse.StatusCode}).");
        var (token, expiresAt) = ReadToken(payload);
        if (string.IsNullOrWhiteSpace(token) || expiresAt <= DateTimeOffset.UtcNow)
            throw new DomainException("DGII no devolvió un token de autenticación vigente.");
        return (token, expiresAt);
    }

    private static string SignXmlPayload(string xml, X509Certificate2 certificate)
    {
        var settings = new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null,
            MaxCharactersInDocument = 2_000_000, MaxCharactersFromEntities = 0 };
        var document = new XmlDocument { PreserveWhitespace = true, XmlResolver = null };
        using (var textReader = new StringReader(xml))
        using (var reader = XmlReader.Create(textReader, settings)) document.Load(reader);
        if (document.DocumentElement is null) throw new DomainException("DGII devolvió un XML de semilla vacío.");

        using var privateKey = certificate.GetRSAPrivateKey();
        if (privateKey is null) throw new DomainException("El certificado no tiene una clave privada RSA utilizable.");
        var signedXml = new SignedXml(document) { SigningKey = privateKey };
        signedXml.SignedInfo!.CanonicalizationMethod = SignedXml.XmlDsigCanonicalizationUrl;
        signedXml.SignedInfo.SignatureMethod = SignedXml.XmlDsigRSASHA256Url;
        var reference = new Reference { Uri = string.Empty, DigestMethod = SignedXml.XmlDsigSHA256Url };
        reference.AddTransform(new XmlDsigEnvelopedSignatureTransform());
        reference.AddTransform(new XmlDsigC14NTransform());
        signedXml.AddReference(reference);
        var keyInfo = new KeyInfo();
        keyInfo.AddClause(new KeyInfoX509Data(certificate));
        signedXml.KeyInfo = keyInfo;
        signedXml.ComputeSignature();
        document.DocumentElement.AppendChild(document.ImportNode(signedXml.GetXml(), true));
        return document.OuterXml;
    }

    private static (string? Token, DateTimeOffset ExpiresAtUtc) ReadToken(string payload)
    {
        try
        {
            using var json = JsonDocument.Parse(payload);
            var root = json.RootElement;
            var token = GetString(root, "token");
            var expires = GetString(root, "expira");
            if (DateTimeOffset.TryParse(expires, out var expiry)) return (token, expiry.ToUniversalTime());
        }
        catch (JsonException) { }

        var readerSettings = new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null, MaxCharactersInDocument = 100_000 };
        var document = new XmlDocument { XmlResolver = null };
        using var textReader = new StringReader(payload);
        using var reader = XmlReader.Create(textReader, readerSettings);
        document.Load(reader);
        var tokenNode = ReadXmlValue(document, "token");
        var expiresNode = ReadXmlValue(document, "expira");
        if (DateTimeOffset.TryParse(expiresNode, out var xmlExpiry)) return (tokenNode, xmlExpiry.ToUniversalTime());
        return (null, DateTimeOffset.MinValue);
    }

    private static (string? TrackId, string? Code, string? Message) ReadFields(string payload,
        string trackIdName, string codeName, string messageName)
    {
        try
        {
            using var json = JsonDocument.Parse(payload);
            var root = json.RootElement;
            return (GetScalar(root, trackIdName), GetScalar(root, codeName), GetScalar(root, messageName));
        }
        catch (JsonException) { }

        try
        {
            var document = LoadSafeXml(payload, 100_000);
            return (ReadXmlValue(document, trackIdName), ReadXmlValue(document, codeName), ReadXmlValue(document, messageName));
        }
        catch (XmlException) { return (null, null, null); }
    }

    private static (string? Code, string? Status, string? Message) ReadApprovalCommercialResponse(string payload)
    {
        try
        {
            using var json = JsonDocument.Parse(payload);
            var root = json.RootElement;
            string? message = null;
            foreach (var property in root.EnumerateObject())
            {
                if (!property.Name.Equals("mensaje", StringComparison.OrdinalIgnoreCase)) continue;
                message = property.Value.ValueKind == JsonValueKind.Array
                    ? string.Join("; ", property.Value.EnumerateArray().Select(item => item.ValueKind == JsonValueKind.String
                        ? item.GetString() : GetScalar(item, "valor")).Where(value => !string.IsNullOrWhiteSpace(value)))
                    : property.Value.ValueKind == JsonValueKind.String ? property.Value.GetString() : null;
                break;
            }
            return (GetScalar(root, "codigo"), GetScalar(root, "estado"), message);
        }
        catch (JsonException) { }

        try
        {
            var document = LoadSafeXml(payload, 100_000);
            var messages = document.SelectNodes("//*[translate(local-name(), 'ABCDEFGHIJKLMNOPQRSTUVWXYZ', 'abcdefghijklmnopqrstuvwxyz')='mensaje']")
                ?.OfType<XmlNode>().Select(node => node.InnerText.Trim()).Where(value => value.Length > 0).ToArray() ?? [];
            return (ReadXmlValue(document, "codigo"), ReadXmlValue(document, "estado"),
                messages.Length == 0 ? null : string.Join("; ", messages));
        }
        catch (XmlException) { return (null, null, null); }
    }

    private static (string? TrackId, string? Code, string? Status, string? Message,
        string? IssuerRnc, string? ElectronicNcf, bool? SequenceUsed) ReadTrackStatus(string payload)
    {
        try
        {
            using var json = JsonDocument.Parse(payload);
            var root = json.RootElement;
            string? message = null;
            if (root.TryGetProperty("mensajes", out var messages) && messages.ValueKind == JsonValueKind.Array)
                message = string.Join("; ", messages.EnumerateArray().Select(item => GetScalar(item, "valor")).Where(item => !string.IsNullOrWhiteSpace(item)));
            return (GetScalar(root, "trackId"), GetScalar(root, "codigo"), GetScalar(root, "estado"), message,
                GetScalar(root, "rnc") ?? GetScalar(root, "rncEmisor"),
                GetScalar(root, "encf") ?? GetScalar(root, "ncfElectronico"),
                bool.TryParse(GetScalar(root, "secuenciaUtilizada"), out var used) ? used : null);
        }
        catch (JsonException) { }

        try
        {
            var document = LoadSafeXml(payload, 100_000);
            return (ReadXmlValue(document, "trackId"), ReadXmlValue(document, "codigo"),
                ReadXmlValue(document, "estado"), ReadXmlValue(document, "valor"),
                ReadXmlValue(document, "rnc") ?? ReadXmlValue(document, "rncEmisor"),
                ReadXmlValue(document, "encf") ?? ReadXmlValue(document, "ncfElectronico"),
                bool.TryParse(ReadXmlValue(document, "secuenciaUtilizada"), out var used) ? used : null);
        }
        catch (XmlException) { return (null, null, null, null, null, null, null); }
    }

    private static IReadOnlyList<DgiiTrackReference> ReadTrackReferences(string payload)
    {
        try
        {
            using var json = JsonDocument.Parse(payload);
            var root = json.RootElement;
            var candidates = new List<JsonElement>();
            if (root.ValueKind == JsonValueKind.Array)
                candidates.AddRange(root.EnumerateArray());
            else if (root.ValueKind == JsonValueKind.Object)
            {
                if (GetScalar(root, "trackId") is not null) candidates.Add(root);
                else
                    foreach (var property in root.EnumerateObject())
                        if (property.Value.ValueKind == JsonValueKind.Array) candidates.AddRange(property.Value.EnumerateArray());
            }
            return candidates.Take(101).Select(item => new DgiiTrackReference(
                GetScalar(item, "trackId"), GetScalar(item, "estado"), GetScalar(item, "fechaRecepcion")))
                .Where(item => !string.IsNullOrWhiteSpace(item.TrackId) && item.TrackId.Length <= 120)
                .DistinctBy(item => item.TrackId, StringComparer.Ordinal)
                .ToArray();
        }
        catch (JsonException)
        {
            var document = LoadSafeXml(payload, 100_000);
            var trackNodes = document.SelectNodes("//*[translate(local-name(), 'ABCDEFGHIJKLMNOPQRSTUVWXYZ', 'abcdefghijklmnopqrstuvwxyz')='trackid']");
            if (trackNodes is null) return [];
            return trackNodes.Cast<XmlNode>().Take(101).Select(trackNode => new DgiiTrackReference(
                    trackNode.InnerText, ReadXmlChild(trackNode.ParentNode, "estado"), ReadXmlChild(trackNode.ParentNode, "fechaRecepcion")))
                .Where(item => !string.IsNullOrWhiteSpace(item.TrackId) && item.TrackId.Length <= 120)
                .DistinctBy(item => item.TrackId, StringComparer.Ordinal)
                .ToArray();
        }
    }

    private static string? ReadXmlChild(XmlNode? parent, string name) => parent?.SelectSingleNode(
        $"./*[translate(local-name(), 'ABCDEFGHIJKLMNOPQRSTUVWXYZ', 'abcdefghijklmnopqrstuvwxyz')='{name.ToLowerInvariant()}']")?.InnerText;

    private static XmlDocument LoadSafeXml(string payload, long maximumCharacters)
    {
        var settings = new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null,
            MaxCharactersInDocument = maximumCharacters, MaxCharactersFromEntities = 0 };
        var document = new XmlDocument { XmlResolver = null };
        using var textReader = new StringReader(payload);
        using var reader = XmlReader.Create(textReader, settings);
        document.Load(reader);
        return document;
    }

    private static string? ReadXmlValue(XmlDocument document, string name)
    {
        var lower = name.ToLowerInvariant();
        return document.SelectSingleNode($"//*[translate(local-name(), 'ABCDEFGHIJKLMNOPQRSTUVWXYZ', 'abcdefghijklmnopqrstuvwxyz')='{lower}']")?.InnerText;
    }

    private static string? GetScalar(JsonElement element, string name)
    {
        if (element.ValueKind != JsonValueKind.Object) return null;
        foreach (var property in element.EnumerateObject())
        {
            if (!property.Name.Equals(name, StringComparison.OrdinalIgnoreCase)) continue;
            return property.Value.ValueKind switch
            {
                JsonValueKind.String => property.Value.GetString(),
                JsonValueKind.Number => property.Value.GetRawText(),
                JsonValueKind.True => "true",
                JsonValueKind.False => "false",
                _ => null
            };
        }
        return null;
    }

    private static string? GetString(JsonElement element, string name)
    {
        foreach (var property in element.EnumerateObject())
            if (property.Name.Equals(name, StringComparison.OrdinalIgnoreCase) && property.Value.ValueKind == JsonValueKind.String)
                return property.Value.GetString();
        return null;
    }

    private static string EnvironmentPath(DgiiEnvironment environment) => environment switch
    {
        DgiiEnvironment.Test => "testecf",
        DgiiEnvironment.Certification => "certecf",
        DgiiEnvironment.Production => "ecf",
        _ => throw new DomainException("El ambiente DGII no es válido.")
    };
}
