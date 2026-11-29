using OJunnySyS.Web.Identity;

namespace OJunnySyS.Web.DependencyInjection;

public static class WebApplicationExtensions
{
    public static WebApplication UseOJunnySySRequestPipeline(this WebApplication app)
    {
        if (!app.Environment.IsDevelopment())
        {
            app.UseExceptionHandler();
            app.UseHsts();
        }
        app.UseWhen(context => !context.Request.Path.StartsWithSegments("/api"),
            branch => branch.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true));
        app.UseHttpsRedirection();
        app.UseRouting();
        app.UseRateLimiter();
        app.UseAuthentication();
        app.UseAuthorization();
        app.Use(async (context, next) =>
        {
            context.RequestServices.GetRequiredService<TenantContext>().SetFromPrincipal(context.User);
            await next();
        });
        app.UseMiddleware<TenantAccessMiddleware>();
        app.UseAntiforgery();
        return app;
    }
}
