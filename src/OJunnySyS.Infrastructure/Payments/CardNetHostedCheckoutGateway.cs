using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Options;
using OJunnySyS.Application.Abstractions;
using OJunnySyS.Application.Contracts;

namespace OJunnySyS.Infrastructure.Payments;

public sealed class CardNetHostedCheckoutGateway(
    HttpClient httpClient,
    IOptions<CardNetHostedCheckoutOptions> options) : ICardNetHostedCheckoutGateway
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    public bool IsEnabled => options.Value.Enabled;

    public async Task<CardNetHostedSession> CreateSessionAsync(CardNetHostedSessionRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var config = options.Value;
        config.Validate();
        ValidateRequest(request, config.Environment);

        var body = new CreateSessionBody(
            TransactionType: "0200",
            CurrencyCode: CurrencyNumericCode(request.CurrencyCode),
            AcquiringInstitutionCode: config.AcquiringInstitutionCode,
            MerchantType: config.MerchantType,
            MerchantNumber: config.MerchantNumber,
            MerchantTerminal: config.MerchantTerminal,
            ReturnUrl: request.ReturnUrl.AbsoluteUri,
            CancelUrl: request.CancelUrl.AbsoluteUri,
            PageLanguaje: "ESP",
            OrdenId: request.OrderId,
            TransactionId: request.TransactionId,
            Tax: request.TaxMinorUnits.ToString("D12", System.Globalization.CultureInfo.InvariantCulture),
            MerchantName: config.MerchantName.ToUpperInvariant(),
            Amount: request.AmountMinorUnits.ToString("D12", System.Globalization.CultureInfo.InvariantCulture));

        try
        {
            using var response = await httpClient.PostAsJsonAsync(new Uri(config.BaseUri, "sessions"), body,
                JsonOptions, cancellationToken);
            response.EnsureSuccessStatusCode();
            var result = await response.Content.ReadFromJsonAsync<CreateSessionResponse>(JsonOptions, cancellationToken)
                ?? throw new InvalidOperationException("CardNET devolvió una respuesta de sesión vacía.");
            if (string.IsNullOrWhiteSpace(result.SessionId) || string.IsNullOrWhiteSpace(result.SessionKey))
                throw new InvalidOperationException("CardNET no devolvió los datos requeridos para consultar la sesión.");
            return new CardNetHostedSession(result.SessionId, result.SessionKey);
        }
        catch (HttpRequestException) { throw new InvalidOperationException("No se pudo completar la solicitud de sesión con CardNET."); }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        { throw new InvalidOperationException("CardNET agotó el tiempo para crear la sesión."); }
    }

    public async Task<CardNetHostedTransactionResult> GetTransactionResultAsync(string sessionId, string sessionKey,
        CancellationToken cancellationToken = default)
    {
        var config = options.Value;
        config.Validate();
        if (string.IsNullOrWhiteSpace(sessionId) || sessionId.Length > 80
            || string.IsNullOrWhiteSpace(sessionKey) || sessionKey.Length > 160)
            throw new ArgumentException("La sesión CardNET no es válida.");

        var uri = new Uri(config.BaseUri,
            $"sessions/{Uri.EscapeDataString(sessionId)}?sk={Uri.EscapeDataString(sessionKey)}");
        try
        {
            using var response = await httpClient.GetAsync(uri, cancellationToken);
            response.EnsureSuccessStatusCode();
            return await response.Content.ReadFromJsonAsync<CardNetHostedTransactionResult>(JsonOptions, cancellationToken)
                ?? throw new InvalidOperationException("CardNET devolvió una respuesta de transacción vacía.");
        }
        catch (HttpRequestException) { throw new InvalidOperationException("No se pudo consultar el resultado de la transacción con CardNET."); }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        { throw new InvalidOperationException("CardNET agotó el tiempo para consultar la transacción."); }
    }

    public Uri GetAuthorizationUri()
    {
        var config = options.Value;
        config.Validate();
        return new Uri(config.BaseUri, "authorize");
    }

    private static void ValidateRequest(CardNetHostedSessionRequest request, CardNetEnvironment environment)
    {
        if (request.AmountMinorUnits is <= 0 or > 999_999_999_999L
            || request.TaxMinorUnits is < 0 or > 999_999_999_999L)
            throw new ArgumentOutOfRangeException(nameof(request), "El importe excede el rango admitido por CardNET.");
        if (request.OrderId.Length is < 1 or > 20 || request.TransactionId.Length != 6
            || !request.TransactionId.All(char.IsAsciiDigit))
            throw new ArgumentException("La orden o el identificador de transacción no cumple el formato CardNET.", nameof(request));
        if (!IsAllowedReturnUrl(request.ReturnUrl, environment) || !IsAllowedReturnUrl(request.CancelUrl, environment))
            throw new ArgumentException("Las URL de retorno de CardNET deben usar HTTPS; QA local permite HTTP solo en localhost.", nameof(request));
        _ = CurrencyNumericCode(request.CurrencyCode);
    }

    private static bool IsAllowedReturnUrl(Uri uri, CardNetEnvironment environment) =>
        uri.IsAbsoluteUri && (uri.Scheme == Uri.UriSchemeHttps
            || environment == CardNetEnvironment.Certification && uri.IsLoopback && uri.Scheme == Uri.UriSchemeHttp);

    private static string CurrencyNumericCode(string currencyCode) => currencyCode.ToUpperInvariant() switch
    {
        "DOP" => "214",
        "USD" => "840",
        _ => throw new ArgumentException("CardNET solo admite las monedas DOP y USD en este checkout.", nameof(currencyCode))
    };

    private sealed record CreateSessionBody(string TransactionType, string CurrencyCode, string AcquiringInstitutionCode,
        string MerchantType, string MerchantNumber, string MerchantTerminal, string ReturnUrl, string CancelUrl,
        string PageLanguaje, string OrdenId, string TransactionId, string Tax, string MerchantName, string Amount);

    private sealed record CreateSessionResponse
    {
        [JsonPropertyName("SESSION")]
        public string? SessionId { get; init; }

        [JsonPropertyName("session-key")]
        public string? SessionKey { get; init; }
    }
}
