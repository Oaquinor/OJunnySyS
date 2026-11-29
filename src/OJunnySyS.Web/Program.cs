using OJunnySyS.Infrastructure.Identity;
using OJunnySyS.Infrastructure.Persistence;
using OJunnySyS.Web.Components;
using OJunnySyS.Web.DependencyInjection;
using OJunnySyS.Web.Endpoints;

var builder = WebApplication.CreateBuilder(args);
builder.AddOJunnySySModules();

var app = builder.Build();
app.UseOJunnySySRequestPipeline();
app.MapOJunnySySEndpoints();

if (builder.Configuration.GetValue<bool>("Database:ApplyMigrationsOnStartup"))
    await DatabaseInitializer.InitializeAsync(app.Services);
await IdentityInitializer.InitializeAsync(app.Services, app.Configuration);

app.MapStaticAssets();
app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode()
    .AddInteractiveWebAssemblyRenderMode()
    .AddAdditionalAssemblies(typeof(OJunnySyS.PosClient.Pages.PosClientPage).Assembly);

app.Run();

public partial class Program { }
