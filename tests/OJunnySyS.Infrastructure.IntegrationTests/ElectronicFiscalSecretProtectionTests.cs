using System.Security.Cryptography;
using Microsoft.AspNetCore.DataProtection;
using OJunnySyS.Infrastructure.Persistence;

namespace OJunnySyS.Infrastructure.IntegrationTests;

[TestClass]
public sealed class ElectronicFiscalSecretProtectionTests
{
    [TestMethod]
    public void Protected_certificate_material_is_scoped_to_its_tenant()
    {
        var keyDirectory = Path.Combine(Path.GetTempPath(), $"ojunnysy-dp-{Guid.NewGuid():N}");
        var tenantOne = Guid.NewGuid();
        var tenantTwo = Guid.NewGuid();
        var plaintext = Convert.ToBase64String(RandomNumberGenerator.GetBytes(64));
        try
        {
            var provider = DataProtectionProvider.Create(new DirectoryInfo(keyDirectory));
            var protector = new DataProtectionSecretProtector(provider);
            var protectedValue = protector.Protect(tenantOne, plaintext);

            Assert.AreEqual(plaintext, protector.Unprotect(tenantOne, protectedValue));
            Assert.Throws<CryptographicException>(() => protector.Unprotect(tenantTwo, protectedValue));
            Assert.AreNotEqual(plaintext, protectedValue);
        }
        finally
        {
            if (Directory.Exists(keyDirectory)) Directory.Delete(keyDirectory, recursive: true);
        }
    }
}
