using Microsoft.AspNetCore.Components.WebAssembly.Hosting;
using OJunnySyS.PosClient.Services;

var builder = WebAssemblyHostBuilder.CreateDefault(args);

builder.Services.AddScoped(sp => new HttpClient { BaseAddress = new Uri(builder.HostEnvironment.BaseAddress) });
builder.Services.AddScoped<PosApiClient>();
builder.Services.AddAuthorizationCore(options =>
{
    options.AddPolicy("CompanyManage", policy => policy.RequireClaim(
        OJunnySyS.Application.Contracts.TenantPermissions.ClaimType,
        OJunnySyS.Application.Contracts.TenantPermissions.CompanyManage));
    options.AddPolicy("ReportsRead", policy => policy.RequireClaim(
        OJunnySyS.Application.Contracts.TenantPermissions.ClaimType,
        OJunnySyS.Application.Contracts.TenantPermissions.ReportsRead));
});
builder.Services.AddCascadingAuthenticationState();
builder.Services.AddAuthenticationStateDeserialization();

await builder.Build().RunAsync();
