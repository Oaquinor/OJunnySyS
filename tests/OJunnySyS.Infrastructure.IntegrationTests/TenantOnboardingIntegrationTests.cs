using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using OJunnySyS.Application.Abstractions;
using OJunnySyS.Application.Contracts;
using OJunnySyS.Domain.Common;
using OJunnySyS.Infrastructure.Identity;
using OJunnySyS.Infrastructure.Persistence;

namespace OJunnySyS.Infrastructure.IntegrationTests;

[TestClass]
public sealed class TenantOnboardingIntegrationTests
{
    [TestMethod]
    public async Task Registration_CreatesIsolatedWorkspace_ConfirmsOwnerAndSeedsOperationalDefaults()
    {
        var connectionString = IntegrationTestDatabase.GetConnectionString();
        if (string.IsNullOrWhiteSpace(connectionString))
            Assert.Inconclusive("Define OJUNNYSYS_TEST_CONNECTION para ejecutar pruebas MySQL aisladas.");

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddDataProtection();
        services.AddDbContext<StoreDbContext>(options => options.UseMySQL(connectionString));
        services.AddIdentityCore<ApplicationUser>()
            .AddRoles<IdentityRole<Guid>>()
            .AddEntityFrameworkStores<StoreDbContext>()
            .AddDefaultTokenProviders();

        using var provider = services.BuildServiceProvider();
        await using var scope = provider.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<StoreDbContext>();
        await db.Database.MigrateAsync();
        var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole<Guid>>>();
        var roleResult = await roleManager.CreateAsync(new IdentityRole<Guid>(AppRoles.Administrator));
        Assert.IsTrue(roleResult.Succeeded, string.Join("; ", roleResult.Errors.Select(x => x.Description)));

        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var onboarding = new TenantOnboardingService(db, userManager, roleManager);
        var suffix = Guid.NewGuid().ToString("N");
        var email = $"onboarding-{suffix}@example.test";
        var companyName = $"Empresa onboarding {suffix[..8]}";
        var registration = await onboarding.RegisterAsync(new TenantRegistrationRequest(
            companyName, "Responsable de prueba", email, "StrongOnboarding!2026", "America/Santo_Domingo", "DOP"));

        var pendingOwner = await userManager.FindByIdAsync(registration.UserId.ToString("D"));
        Assert.IsNotNull(pendingOwner);
        Assert.AreEqual(email, pendingOwner.Email);
        Assert.IsFalse(pendingOwner.EmailConfirmed, "La empresa no habilita acceso antes de confirmar el correo.");
        Assert.IsTrue(await userManager.IsInRoleAsync(pendingOwner, AppRoles.Administrator));
        Assert.IsNotNull(pendingOwner.TenantId);

        Assert.IsTrue(await onboarding.ConfirmEmailAsync(pendingOwner.Id, registration.ConfirmationToken));
        var confirmedOwner = await userManager.FindByIdAsync(registration.UserId.ToString("D"));
        Assert.IsNotNull(confirmedOwner);
        Assert.IsTrue(confirmedOwner.EmailConfirmed);

        var tenantId = confirmedOwner.TenantId!.Value;
        db.CurrentTenantId = tenantId;
        var tenant = await db.Tenants.SingleAsync(x => x.Id == tenantId);
        Assert.AreEqual(companyName, tenant.Name);
        Assert.AreEqual("DOP", tenant.CurrencyCode);
        Assert.AreEqual(1, await db.Warehouses.CountAsync(x => x.Code == "MAIN"));
        Assert.AreEqual(1, await db.PosRegisters.CountAsync(x => x.Code == "MAIN"));
        Assert.IsTrue(await db.ChartAccounts.CountAsync() >= 15, "El espacio nuevo debe tener el plan contable base.");
        Assert.IsTrue(await db.TenantPaymentMethods.CountAsync() >= 3, "El espacio nuevo debe tener medios de pago iniciales.");

        var duplicateRejected = false;
        try
        {
            await onboarding.RegisterAsync(new TenantRegistrationRequest(
                "Empresa duplicada", "Otro responsable", email, "StrongOnboarding!2026"));
        }
        catch (DomainException) { duplicateRejected = true; }
        Assert.IsTrue(duplicateRejected, "Un correo no puede crear más de un espacio propietario.");
        Assert.AreEqual(1, await db.Tenants.IgnoreQueryFilters().CountAsync(x => x.Name == companyName));
    }
}
