using OJunnySyS.Infrastructure;
using OJunnySyS.Web.Services;

namespace OJunnySyS.Web.DependencyInjection;

public static class WebApplicationBuilderExtensions
{
    public static WebApplicationBuilder AddOJunnySySModules(this WebApplicationBuilder builder)
    {
        builder.Services.AddOJunnySySPresentation();
        builder.Services.AddOJunnySySRateLimiting();
        builder.Services.AddOJunnySySIdentity(builder.Environment);
        builder.Services.AddOJunnySySAuthorization();

        var connectionString = builder.Configuration.GetConnectionString("OjunnySyS")
            ?? throw new InvalidOperationException("Configure la conexión MySQL con ConnectionStrings__OjunnySyS.");
        var businessTimeZone = builder.Configuration["BusinessTimeZone"] ?? "America/Santo_Domingo";
        builder.Services.AddInfrastructure(connectionString, businessTimeZone);
        builder.Services.AddHealthChecks().AddCheck<MySqlReadinessCheck>("mysql", tags: ["ready"]);
        builder.Services.AddOJunnySySApplicationServices();
        return builder;
    }
}
