using Microsoft.AspNetCore.DataProtection;
using OJunnySyS.Application.Abstractions;

namespace OJunnySyS.Infrastructure.Persistence;

public sealed class DataProtectionSecretProtector(IDataProtectionProvider provider) : ISecretProtector
{
    public string Protect(Guid tenantId, string plaintext)
    {
        if (tenantId == Guid.Empty) throw new ArgumentException("TenantId is required.", nameof(tenantId));
        return provider.CreateProtector("OJunnySyS.ElectronicFiscalSecrets.v1", tenantId.ToString("N")).Protect(plaintext);
    }

    public string Unprotect(Guid tenantId, string protectedValue)
    {
        if (tenantId == Guid.Empty) throw new ArgumentException("TenantId is required.", nameof(tenantId));
        return provider.CreateProtector("OJunnySyS.ElectronicFiscalSecrets.v1", tenantId.ToString("N")).Unprotect(protectedValue);
    }
}
