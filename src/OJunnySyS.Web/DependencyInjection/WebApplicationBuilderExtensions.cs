using OJunnySyS.Infrastructure;
using OJunnySyS.Web.Services;
using Microsoft.AspNetCore.DataProtection;
using System.Security.Cryptography.X509Certificates;

namespace OJunnySyS.Web.DependencyInjection;

public static class WebApplicationBuilderExtensions
{
    public static WebApplicationBuilder AddOJunnySySModules(this WebApplicationBuilder builder)
    {
        builder.Services.AddOJunnySySDataProtection(builder.Configuration, builder.Environment.ContentRootPath);
        builder.Services.AddOJunnySySPresentation();
        builder.Services.AddOJunnySySRateLimiting(builder.Configuration, builder.Environment.IsDevelopment());
        builder.Services.AddOJunnySySIdentity(builder.Environment);
        builder.Services.AddOJunnySySAuthorization();

        var connectionString = builder.Configuration.GetConnectionString("OjunnySyS")
            ?? throw new InvalidOperationException("Configure la conexión MySQL con ConnectionStrings__OjunnySyS.");
        var businessTimeZone = builder.Configuration["BusinessTimeZone"] ?? "America/Santo_Domingo";
        builder.Services.AddInfrastructure(connectionString, businessTimeZone, builder.Configuration);
        builder.Services.AddHealthChecks().AddCheck<MySqlReadinessCheck>("mysql", tags: ["ready"]);
        builder.Services.AddOJunnySySApplicationServices();
        return builder;
    }

    private static IServiceCollection AddOJunnySySDataProtection(this IServiceCollection services, IConfiguration configuration, string contentRootPath)
    {
        var applicationName = configuration["DataProtection:ApplicationName"] ?? contentRootPath;
        var dataProtection = services.AddDataProtection().SetApplicationName(applicationName);
        var keyRingDirectory = configuration["DataProtection:KeyRingDirectory"];
        var certificatePath = configuration["DataProtection:KeyEncryptionCertificatePath"];
        if (!string.IsNullOrWhiteSpace(keyRingDirectory))
        {
            if (string.IsNullOrWhiteSpace(certificatePath))
                throw new InvalidOperationException("Si DataProtection:KeyRingDirectory está configurado, define también un certificado PFX para cifrar el anillo de claves.");
            var password = configuration["DataProtection:KeyEncryptionCertificatePassword"];
            // Data Protection retains the certificate for key generation and rotation during the host lifetime.
            var certificate = X509CertificateLoader.LoadPkcs12FromFile(certificatePath, password,
                X509KeyStorageFlags.EphemeralKeySet);
            dataProtection.PersistKeysToFileSystem(new DirectoryInfo(keyRingDirectory));
            dataProtection.ProtectKeysWithCertificate(certificate);
        }
        return services;
    }
}
