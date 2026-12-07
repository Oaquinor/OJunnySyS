using OJunnySyS.Application.Contracts;

namespace OJunnySyS.Application.Abstractions;

public interface ICardNetHostedCheckoutGateway
{
    bool IsEnabled { get; }
    Task<CardNetHostedSession> CreateSessionAsync(CardNetHostedSessionRequest request,
        CancellationToken cancellationToken = default);
    Task<CardNetHostedTransactionResult> GetTransactionResultAsync(string sessionId, string sessionKey,
        CancellationToken cancellationToken = default);
    Uri GetAuthorizationUri();
}
