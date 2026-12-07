using System.Net;
using System.Text;
using Microsoft.Extensions.Options;
using OJunnySyS.Application.Contracts;
using OJunnySyS.Infrastructure.Payments;

namespace OJunnySyS.Infrastructure.IntegrationTests;

[TestClass]
public sealed class CardNetHostedCheckoutGatewayTests
{
    [TestMethod]
    public async Task Create_session_uses_hosted_cardnet_payload_and_parses_provider_session()
    {
        var handler = new StubHandler(_ => Json(HttpStatusCode.OK,
            "{\"SESSION\":\"session-123\",\"session-key\":\"secret-key\"}"));
        var gateway = CreateGateway(handler);

        var session = await gateway.CreateSessionAsync(Request());

        Assert.AreEqual("session-123", session.SessionId);
        Assert.AreEqual("secret-key", session.SessionKey);
        Assert.AreEqual(HttpMethod.Post, handler.Method);
        Assert.AreEqual("https://labservicios.cardnet.com.do/sessions", handler.Uri?.AbsoluteUri);
        StringAssert.Contains(handler.Body!, "\"TransactionType\":\"0200\"");
        StringAssert.Contains(handler.Body!, "\"CurrencyCode\":\"214\"");
        StringAssert.Contains(handler.Body!, "\"Amount\":\"000000125000\"");
        StringAssert.Contains(handler.Body!, "\"OrdenId\":\"OJ-INV-123456789\"");
        Assert.IsFalse(handler.Body!.Contains("card-number", StringComparison.OrdinalIgnoreCase));
        Assert.IsFalse(handler.Body.Contains("cvv", StringComparison.OrdinalIgnoreCase));
    }

    [TestMethod]
    public async Task Transaction_result_is_read_from_server_and_parses_cardnet_field_names()
    {
        var handler = new StubHandler(_ => Json(HttpStatusCode.OK,
            "{\"OrdenID\":\"OJ-INV-123456789\",\"TransactionID\":\"123456\",\"ResponseCode\":\"00\",\"RemoteResponseCode\":\"00\",\"AuthorizationCode\":\"009876\",\"RetrievalReferenceNumber\":\"000000012345\"}"));
        var gateway = CreateGateway(handler);

        var result = await gateway.GetTransactionResultAsync("session/123", "secret&key");

        Assert.AreEqual("https://labservicios.cardnet.com.do/sessions/session%2F123?sk=secret%26key", handler.Uri?.AbsoluteUri);
        Assert.AreEqual("OJ-INV-123456789", result.OrderId);
        Assert.AreEqual("123456", result.TransactionId);
        Assert.AreEqual("00", result.ResponseCode);
        Assert.AreEqual("00", result.RemoteResponseCode);
        Assert.AreEqual("009876", result.AuthorizationCode);
        Assert.AreEqual("000000012345", result.RetrievalReferenceNumber);
    }

    [TestMethod]
    public async Task Production_checkout_rejects_http_return_urls_before_network_request()
    {
        var handler = new StubHandler(_ => Json(HttpStatusCode.OK, "{}"));
        var gateway = CreateGateway(handler, CardNetEnvironment.Production);
        var request = Request() with { ReturnUrl = new Uri("http://localhost/return") };

        await Assert.ThrowsExactlyAsync<ArgumentException>(() => gateway.CreateSessionAsync(request));
        Assert.IsNull(handler.Uri);
    }

    [TestMethod]
    public async Task Disabled_checkout_does_not_make_provider_requests()
    {
        var handler = new StubHandler(_ => Json(HttpStatusCode.OK, "{}"));
        var gateway = CreateGateway(handler, enabled: false);

        await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => gateway.CreateSessionAsync(Request()));
        Assert.IsNull(handler.Uri);
    }

    private static CardNetHostedSessionRequest Request() => new(125_000, 0, "DOP",
        "OJ-INV-123456789", "123456", new Uri("https://ojunny.example/cardnet/return"),
        new Uri("https://ojunny.example/cardnet/cancel"));

    private static CardNetHostedCheckoutGateway CreateGateway(StubHandler handler,
        CardNetEnvironment environment = CardNetEnvironment.Certification, bool enabled = true) =>
        new(new HttpClient(handler), Options.Create(new CardNetHostedCheckoutOptions
        {
            Enabled = enabled,
            Environment = environment,
            MerchantNumber = "349000000",
            MerchantTerminal = "58585858",
            AcquiringInstitutionCode = "349",
            MerchantType = "7997",
            MerchantName = "OJUNNYSYS SANTO DOMINGO DO"
        }));

    private static HttpResponseMessage Json(HttpStatusCode statusCode, string content) => new(statusCode)
    {
        Content = new StringContent(content, Encoding.UTF8, "application/json")
    };

    private sealed class StubHandler(Func<HttpRequestMessage, HttpResponseMessage> responseFactory) : HttpMessageHandler
    {
        public HttpMethod? Method { get; private set; }
        public Uri? Uri { get; private set; }
        public string? Body { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Method = request.Method;
            Uri = request.RequestUri;
            Body = request.Content is null ? null : await request.Content.ReadAsStringAsync(cancellationToken);
            return responseFactory(request);
        }
    }
}
