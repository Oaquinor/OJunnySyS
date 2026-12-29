using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.DependencyInjection;
using OJunnySyS.Web.DependencyInjection;

namespace OJunnySyS.Web.Tests;

[TestClass]
public sealed class DataProtectionKeyRingTests
{
    [TestMethod]
    public async Task Configured_certificate_encrypts_new_keys_and_survives_host_restart()
    {
        var root = Path.Combine(Path.GetTempPath(), "ojunny-dp-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            var certificatePath = Path.Combine(root, "qa.pfx");
            var keyRing = Path.Combine(root, "keys");
            var password = Guid.NewGuid().ToString("N");
            var applicationName = "OJunnySyS-test-" + Guid.NewGuid().ToString("N");
            using var rsa = RSA.Create(2048);
            var request = new CertificateRequest("CN=Key Ring Test", rsa, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
            using (var certificate = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddMinutes(-1), DateTimeOffset.UtcNow.AddDays(2)))
                File.WriteAllBytes(certificatePath, certificate.Export(X509ContentType.Pfx, password));

            WebApplication BuildHost()
            {
                var builder = WebApplication.CreateBuilder(new WebApplicationOptions { Args = [], EnvironmentName = "Development" });
                // This test never opens a database connection; only its Data Protection provider is resolved.
                builder.Configuration["ConnectionStrings:OjunnySyS"] = "Server=127.0.0.1;Port=1;Database=qa_no_connection;User ID=test;Password=";
                builder.Configuration["DataProtection:ApplicationName"] = applicationName;
                builder.Configuration["DataProtection:KeyRingDirectory"] = keyRing;
                builder.Configuration["DataProtection:KeyEncryptionCertificatePath"] = certificatePath;
                builder.Configuration["DataProtection:KeyEncryptionCertificatePassword"] = password;
                builder.AddOJunnySySModules();
                return builder.Build();
            }

            string encrypted;
            await using (var host = BuildHost())
            {
                var protector = host.Services.GetRequiredService<IDataProtectionProvider>().CreateProtector("credential-test");
                encrypted = protector.Protect("synthetic value");
                Assert.AreEqual("synthetic value", protector.Unprotect(encrypted));
            }

            var xml = Directory.GetFiles(keyRing, "key-*.xml").Single();
            StringAssert.Contains(File.ReadAllText(xml), "EncryptedKey");
            await using (var restarted = BuildHost())
            {
                var protector = restarted.Services.GetRequiredService<IDataProtectionProvider>().CreateProtector("credential-test");
                Assert.AreEqual("synthetic value", protector.Unprotect(encrypted));
            }
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }
}
