using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Components.Server.Circuits;

namespace OJunnySyS.Web.Identity;

public sealed class TenantContextCircuitHandler(
    AuthenticationStateProvider authenticationStateProvider,
    TenantContext tenantContext) : CircuitHandler
{
    public override Task OnCircuitOpenedAsync(Circuit circuit, CancellationToken cancellationToken) =>
        SynchronizeTenantContextAsync();

    public override Task OnConnectionUpAsync(Circuit circuit, CancellationToken cancellationToken) =>
        SynchronizeTenantContextAsync();

    private async Task SynchronizeTenantContextAsync()
    {
        var authenticationState = await authenticationStateProvider.GetAuthenticationStateAsync();
        tenantContext.SetFromPrincipal(authenticationState.User);
    }
}
