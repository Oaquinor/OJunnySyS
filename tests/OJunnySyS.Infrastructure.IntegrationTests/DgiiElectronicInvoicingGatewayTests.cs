using System.Net;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using OJunnySyS.Application.Contracts;
using OJunnySyS.Domain.Fiscal;
using OJunnySyS.Infrastructure.Persistence;
using OJunnySyS.Infrastructure.Fiscal;

namespace OJunnySyS.Infrastructure.IntegrationTests;

[TestClass]
public sealed class DgiiElectronicInvoicingGatewayTests
{
    [TestMethod]
    public async Task Authentication_signs_the_seed_and_returns_only_the_token_expiry()
    {
        var requests = new List<(HttpMethod Method, string Path, string? Body)>();
        using var handler = new StubHttpMessageHandler(async request =>
        {
            var body = request.Content is null ? null : await request.Content.ReadAsStringAsync();
            requests.Add((request.Method, request.RequestUri!.PathAndQuery, body));
            return request.Method == HttpMethod.Get
                ? new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("<SemillaModel><valor>sample-seed</valor><fecha>2026-12-02T12:00:00-04:00</fecha></SemillaModel>", Encoding.UTF8, "application/xml") }
                : new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent($"{{\"token\":\"hidden-token\",\"expira\":\"{DateTimeOffset.UtcNow.AddMinutes(50):O}\"}}", Encoding.UTF8, "application/json") };
        });
        using var http = new HttpClient(handler);
        using var rsa = RSA.Create(2048);
        var request = new CertificateRequest("CN=OJunnySyS test", rsa, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        using var certificate = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddMinutes(-1), DateTimeOffset.UtcNow.AddDays(2));
        var gateway = new DgiiElectronicInvoicingGateway(http, new DgiiElectronicFiscalXmlValidator());

        var expiresAt = await gateway.AuthenticateAsync(DgiiEnvironment.Test, certificate);

        Assert.IsTrue(expiresAt > DateTimeOffset.UtcNow.AddMinutes(40));
        Assert.AreEqual(2, requests.Count);
        Assert.AreEqual(HttpMethod.Get, requests[0].Method);
        Assert.AreEqual("/testecf/autenticacion/api/autenticacion/semilla", requests[0].Path);
        Assert.AreEqual(HttpMethod.Post, requests[1].Method);
        Assert.AreEqual("/testecf/autenticacion/api/autenticacion/validarsemilla", requests[1].Path);
        Assert.IsTrue(requests[1].Body!.Contains("name=xml", StringComparison.OrdinalIgnoreCase));
        Assert.IsTrue(requests[1].Body!.Contains("<Signature", StringComparison.Ordinal));
        Assert.IsTrue(requests[1].Body!.Contains("sample-seed", StringComparison.Ordinal));
        Assert.IsFalse(requests.Any(x => x.Body?.Contains("hidden-token", StringComparison.Ordinal) == true));
    }

    [TestMethod]
    public async Task Submission_and_track_query_use_authenticated_DGII_routes()
    {
        var requests = new List<(string Method, string Path, string? Authorization, string? Body)>();
        using var handler = new StubHttpMessageHandler(async request =>
        {
            var body = request.Content is null ? null : await request.Content.ReadAsStringAsync();
            requests.Add((request.Method.Method, request.RequestUri!.PathAndQuery, request.Headers.Authorization?.ToString(), body));
            var path = request.RequestUri.AbsolutePath;
            var content = path.EndsWith("validarsemilla", StringComparison.OrdinalIgnoreCase)
                ? $"{{\"token\":\"hidden-token\",\"expira\":\"{DateTimeOffset.UtcNow.AddMinutes(50):O}\"}}"
                : path.EndsWith("FacturasElectronicas", StringComparison.OrdinalIgnoreCase)
                    ? "{\"trackId\":\"server-track-id\",\"error\":null,\"mensaje\":null}"
                    : "{\"trackId\":\"server-track-id\",\"codigo\":0,\"estado\":\"Aceptado\",\"rnc\":\"101010101\",\"encf\":\"E310000000001\",\"secuenciaUtilizada\":true,\"mensajes\":[]}";
            return path.EndsWith("/semilla", StringComparison.OrdinalIgnoreCase)
                ? new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("<SemillaModel><valor>seed</valor></SemillaModel>", Encoding.UTF8, "application/xml") }
                : new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(content, Encoding.UTF8, "application/json") };
        });
        using var http = new HttpClient(handler);
        using var rsa = RSA.Create(2048);
        var request = new CertificateRequest("CN=OJunnySyS transmission test", rsa, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        using var certificate = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddMinutes(-1), DateTimeOffset.UtcNow.AddDays(2));
        var gateway = new DgiiElectronicInvoicingGateway(http, new DgiiElectronicFiscalXmlValidator());

        var validator = new DgiiElectronicFiscalXmlValidator();
        var signedEcf = CreateSignedConsumerEcf(validator, certificate);
        var receipt = await gateway.SubmitAsync(DgiiEnvironment.Certification, certificate, signedEcf);
        var status = await gateway.QueryTrackIdAsync(DgiiEnvironment.Certification, certificate, receipt.TrackId!);

        Assert.AreEqual("server-track-id", receipt.TrackId);
        Assert.AreEqual("Aceptado", status.Status);
        Assert.AreEqual("0", status.ResponseCode);
        Assert.AreEqual("101010101", status.IssuerRnc);
        Assert.AreEqual("E310000000001", status.ElectronicNcf);
        Assert.IsTrue(status.SequenceUsed);
        Assert.AreEqual(6, requests.Count);
        Assert.AreEqual("/certecf/recepcion/api/FacturasElectronicas", requests[2].Path);
        Assert.AreEqual("Bearer hidden-token", requests[2].Authorization);
        Assert.IsTrue(requests[2].Body!.Contains("name=xml", StringComparison.OrdinalIgnoreCase));
        Assert.IsTrue(requests[2].Body!.Contains("<ECF>", StringComparison.Ordinal));
        Assert.IsTrue(requests[5].Path.StartsWith("/certecf/consultarresultado/api/consultas/estado?trackid=", StringComparison.OrdinalIgnoreCase));
        Assert.AreEqual("Bearer hidden-token", requests[5].Authorization);
        Assert.IsFalse(requests.Any(x => x.Body?.Contains("hidden-token", StringComparison.Ordinal) == true));
    }

    [TestMethod]
    public async Task Commercial_approval_uses_the_DGII_ACECF_endpoint_and_reads_the_immediate_result()
    {
        var requests = new List<(string Method, string Path, string? Authorization, string? Body)>();
        using var handler = new StubHttpMessageHandler(async request =>
        {
            var body = request.Content is null ? null : await request.Content.ReadAsStringAsync();
            requests.Add((request.Method.Method, request.RequestUri!.PathAndQuery, request.Headers.Authorization?.ToString(), body));
            var path = request.RequestUri.AbsolutePath;
            if (path.EndsWith("/semilla", StringComparison.OrdinalIgnoreCase))
                return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("<SemillaModel><valor>seed</valor></SemillaModel>", Encoding.UTF8, "application/xml") };
            if (path.EndsWith("validarsemilla", StringComparison.OrdinalIgnoreCase))
                return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent($"{{\"token\":\"hidden-token\",\"expira\":\"{DateTimeOffset.UtcNow.AddMinutes(50):O}\"}}", Encoding.UTF8, "application/json") };
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("{\"mensaje\":[\"Aprobación comercial aprobada\"],\"estado\":\"1\",\"codigo\":\"1\"}", Encoding.UTF8, "application/json")
            };
        });
        using var http = new HttpClient(handler);
        using var rsa = RSA.Create(2048);
        var request = new CertificateRequest("CN=OJunnySyS ACECF test", rsa, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        using var certificate = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddMinutes(-1), DateTimeOffset.UtcNow.AddDays(2));
        var validator = new DgiiElectronicFiscalXmlValidator();
        var gateway = new DgiiElectronicInvoicingGateway(http, validator);
        const string unsignedApproval = "<ACECF><DetalleAprobacionComercial><Version>1.0</Version><RNCEmisor>101010101</RNCEmisor><eNCF>E310000000001</eNCF><FechaEmision>01-01-2026</FechaEmision><MontoTotal>100.00</MontoTotal><RNCComprador>131123456</RNCComprador><Estado>1</Estado><FechaHoraAprobacionComercial>01-01-2026 12:00:00</FechaHoraAprobacionComercial></DetalleAprobacionComercial></ACECF>";
        var signedApproval = gateway.SignXml("ACECF", unsignedApproval, certificate);

        var result = await gateway.SubmitApprovalCommercialAsync(DgiiEnvironment.Certification, certificate, signedApproval);

        Assert.AreEqual("1", result.Status);
        Assert.AreEqual("1", result.ResponseCode);
        StringAssert.Contains(result.Message!, "aprobada");
        Assert.IsNull(result.TrackId);
        Assert.AreEqual(3, requests.Count);
        Assert.AreEqual("POST", requests[2].Method);
        Assert.AreEqual("/certecf/aprobacioncomercial/api/aprobacioncomercial", requests[2].Path);
        Assert.AreEqual("Bearer hidden-token", requests[2].Authorization);
        StringAssert.Contains(requests[2].Body!, "name=xml");
        StringAssert.Contains(requests[2].Body!, "ACECF.xml");
        StringAssert.Contains(requests[2].Body!, "<ACECF>");
        Assert.IsFalse(requests.Any(x => x.Body?.Contains("hidden-token", StringComparison.Ordinal) == true));
    }

    [TestMethod]
    public async Task Track_id_recovery_uses_the_DGII_lookup_by_issuer_RNC_and_eNCF()
    {
        var requests = new List<(string Path, string? Authorization)>();
        using var handler = new StubHttpMessageHandler(request =>
        {
            requests.Add((request.RequestUri!.PathAndQuery, request.Headers.Authorization?.ToString()));
            var content = request.RequestUri.AbsolutePath.EndsWith("validarsemilla", StringComparison.OrdinalIgnoreCase)
                ? $"{{\"token\":\"hidden-token\",\"expira\":\"{DateTimeOffset.UtcNow.AddMinutes(50):O}\"}}"
                : "[{\"trackId\":\"recovered-track-9\",\"estado\":\"En proceso\",\"fechaRecepcion\":\"2026-12-05T14:00:00\"}]";
            return Task.FromResult(request.RequestUri.AbsolutePath.EndsWith("/semilla", StringComparison.OrdinalIgnoreCase)
                ? new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("<SemillaModel><valor>seed</valor></SemillaModel>", Encoding.UTF8, "application/xml") }
                : new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(content, Encoding.UTF8, "application/json") });
        });
        using var http = new HttpClient(handler);
        using var rsa = RSA.Create(2048);
        var request = new CertificateRequest("CN=OJunnySyS track recovery test", rsa, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        using var certificate = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddMinutes(-1), DateTimeOffset.UtcNow.AddDays(2));
        var gateway = new DgiiElectronicInvoicingGateway(http, new DgiiElectronicFiscalXmlValidator());

        var tracks = await gateway.QueryTrackIdsAsync(DgiiEnvironment.Certification, certificate, "101010101", "E310000000001");

        Assert.AreEqual(1, tracks.Count);
        Assert.AreEqual("recovered-track-9", tracks[0].TrackId);
        Assert.AreEqual("En proceso", tracks[0].Status);
        Assert.AreEqual("2026-12-05T14:00:00", tracks[0].ReceivedAt);
        Assert.IsTrue(requests[2].Path.StartsWith("/certecf/consultatrackids/api/trackids/consulta?", StringComparison.OrdinalIgnoreCase));
        StringAssert.Contains(requests[2].Path, "rncemisor=101010101");
        StringAssert.Contains(requests[2].Path, "encf=E310000000001");
        Assert.AreEqual("Bearer hidden-token", requests[2].Authorization);
    }

    [TestMethod]
    public async Task Submits_a_signed_RFCE_to_the_dedicated_DGII_host_and_reads_synchronous_result()
    {
        var requests = new List<(Uri Url, string? Authorization, string? Body)>();
        using var handler = new StubHttpMessageHandler(async request =>
        {
            var body = request.Content is null ? null : await request.Content.ReadAsStringAsync();
            requests.Add((request.RequestUri!, request.Headers.Authorization?.ToString(), body));
            var path = request.RequestUri!.AbsolutePath;
            var content = path.EndsWith("validarsemilla", StringComparison.OrdinalIgnoreCase)
                ? $"{{\"token\":\"hidden-token\",\"expira\":\"{DateTimeOffset.UtcNow.AddMinutes(50):O}\"}}"
                : "{\"codigo\":\"1\",\"estado\":\"Aceptado\",\"mensajes\":[],\"encf\":\"E320000000001\",\"secuenciaUtilizada\":true}";
            return path.EndsWith("/semilla", StringComparison.OrdinalIgnoreCase)
                ? new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("<SemillaModel><valor>seed</valor></SemillaModel>", Encoding.UTF8, "application/xml") }
                : new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(content, Encoding.UTF8, "application/json") };
        });
        using var http = new HttpClient(handler);
        using var rsa = RSA.Create(2048);
        var request = new CertificateRequest("CN=OJunnySyS RFCE test", rsa, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        using var certificate = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddMinutes(-1), DateTimeOffset.UtcNow.AddDays(2));
        var validator = new DgiiElectronicFiscalXmlValidator();
        var builder = new DgiiConsumerInvoiceXmlBuilder(validator);
        var signedEcf = CreateSignedConsumerEcf(validator, certificate);
        var rfceDraft = builder.BuildSummary(signedEcf);
        var gateway = new DgiiElectronicInvoicingGateway(http, validator);
        var signedRfce = gateway.SignXml("RFCE32", rfceDraft.Xml, certificate);

        var response = await gateway.SubmitAsync(DgiiEnvironment.Certification, certificate, signedRfce,
            consumerInvoiceSummary: true);

        Assert.AreEqual("Aceptado", response.Status);
        Assert.AreEqual("E320000000001", response.ElectronicNcf);
        Assert.IsTrue(response.SequenceUsed);
        Assert.AreEqual("fc.dgii.gov.do", requests[2].Url.Host);
        Assert.AreEqual("/certecf/recepcionfc/api/recepcion/ecf", requests[2].Url.AbsolutePath);
        Assert.AreEqual("Bearer hidden-token", requests[2].Authorization);
        Assert.IsTrue(requests[2].Body!.Contains("<RFCE>", StringComparison.Ordinal));
    }

    [TestMethod]
    public void Signs_a_generated_consumer_eCF_and_validates_the_signed_document_against_DGII_XSD()
    {
        using var rsa = RSA.Create(2048);
        var request = new CertificateRequest("CN=OJunnySyS e-CF signing test", rsa, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        using var certificate = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddMinutes(-1), DateTimeOffset.UtcNow.AddDays(2));
        var validator = new DgiiElectronicFiscalXmlValidator();
        var builder = new DgiiConsumerInvoiceXmlBuilder(validator);
        var draft = new DgiiConsumerInvoiceDraft("101010101", "Comercio Demo SRL", "Av. Principal 123", null,
            null, null, "Consumidor final", null, null, "E320000000001", DateTimeOffset.UtcNow,
            DateTimeOffset.UtcNow, "01", "1", [new("1", 118m)],
            [new("SKU-1", "Producto de prueba", 1, 100m, 0m, 100m, 18m, DgiiTaxIndicator.Itbis18Percent, 0.18m)],
            IssuerMunicipality: "010100", IssuerProvince: "010000");
        var unsignedXml = builder.Build(draft);
        var gateway = new DgiiElectronicInvoicingGateway(new HttpClient(new StubHttpMessageHandler(_ => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)))), validator);

        var signedXml = gateway.SignXml("32", unsignedXml, certificate);

        StringAssert.Contains(signedXml, "<Signature");
        validator.ValidateElectronicFiscalXml("32", signedXml);
    }

    private static string CreateSignedConsumerEcf(DgiiElectronicFiscalXmlValidator validator, X509Certificate2 certificate)
    {
        var builder = new DgiiConsumerInvoiceXmlBuilder(validator);
        var draft = new DgiiConsumerInvoiceDraft("101010101", "Comercio Demo SRL", "Av. Principal 123", null,
            null, null, "Consumidor final", null, null, "E320000000001", DateTimeOffset.UtcNow,
            DateTimeOffset.UtcNow, "01", "1", [new("1", 118m)],
            [new("SKU-1", "Producto de prueba", 1, 100m, 0m, 100m, 18m, DgiiTaxIndicator.Itbis18Percent, 0.18m)],
            IssuerMunicipality: "010100", IssuerProvince: "010000");
        var unsignedXml = builder.Build(draft);
        var gateway = new DgiiElectronicInvoicingGateway(new HttpClient(new StubHttpMessageHandler(_ =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)))), validator);
        return gateway.SignXml("32", unsignedXml, certificate);
    }

    private sealed class StubHttpMessageHandler(Func<HttpRequestMessage, Task<HttpResponseMessage>> send) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) => send(request);
    }
}
