using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OJunnySyS.Application.Abstractions;
using OJunnySyS.Infrastructure.Persistence;
using OJunnySyS.Infrastructure.Identity;
using OJunnySyS.Infrastructure.Fiscal;
using OJunnySyS.Infrastructure.Payments;

namespace OJunnySyS.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, string connectionString, string businessTimeZone,
        IConfiguration configuration)
    {
        services.Configure<DgiiIncomingSignatureOptions>(configuration.GetSection("ElectronicFiscal:Inbound"));
        services.Configure<CardNetHostedCheckoutOptions>(configuration.GetSection("CardNet"));
        services.AddDbContextFactory<StoreDbContext>(options => options.UseMySQL(connectionString));
        services.AddSingleton(_ => new HttpClient { Timeout = TimeSpan.FromSeconds(20) });
        services.AddScoped<ICardNetHostedCheckoutGateway, CardNetHostedCheckoutGateway>();
        services.AddScoped<ISalesRepository, EfSalesRepository>();
        services.AddScoped<IDiningService, EfSalesRepository>();
        services.AddScoped<ISalesInvoiceRepository, EfSalesRepository>();
        services.AddSingleton<IPaymentQrCodeRenderer, PaymentQrCodeRenderer>();
        services.AddSingleton<IQrCodeRenderer>(provider => provider.GetRequiredService<IPaymentQrCodeRenderer>());
        services.AddSingleton<IBarcodeRenderer, Code128BarcodeRenderer>();
        services.AddScoped<ICashSessionRepository, EfCashSessionRepository>();
        services.AddScoped<IPurchaseOrderRepository, EfPurchaseOrderRepository>();
        services.AddScoped<IProductCatalogRepository, EfProductCatalogRepository>();
        services.AddScoped<IPriceListRepository, EfPriceListRepository>();
        services.AddScoped<IInventoryOperationsRepository, EfInventoryOperationsRepository>();
        services.AddScoped<IManufacturingService, EfInventoryOperationsRepository>();
        services.AddScoped<IReceivablesRepository, EfReceivablesRepository>();
        services.AddScoped<IPayablesRepository, EfPayablesRepository>();
        services.AddScoped<ICustomerRepository, EfCustomerRepository>();
        services.AddScoped<ICustomFieldRepository, EfCustomFieldRepository>();
        services.AddScoped<ISupplierRepository, EfSupplierRepository>();
        services.AddScoped<IAuditLogRepository, EfAuditLogRepository>();
        services.AddScoped<IPlatformAuditRepository, EfPlatformAuditRepository>();
        services.AddScoped<IAttachmentRetentionRepository, EfAttachmentRetentionRepository>();
        services.AddScoped<IParkedSaleRepository, EfParkedSaleRepository>();
        services.AddScoped<ISalesQuoteRepository, EfSalesQuoteRepository>();
        services.AddScoped<IPurchaseRequestRepository, EfPurchaseRequestRepository>();
        services.AddScoped<ISupplierInvoiceRepository, EfSupplierInvoiceRepository>();
        services.AddScoped<ISupplierCreditNoteRepository, EfSupplierCreditNoteRepository>();
        services.AddScoped<ISupplierAdvanceRepository, EfSupplierAdvanceRepository>();
        services.AddScoped<ICustomerAdvanceRepository, EfCustomerAdvanceRepository>();
        services.AddScoped<IPayrollRepository, EfPayrollRepository>();
        services.AddScoped<IRecruitmentRepository, EfRecruitmentRepository>();
        services.AddScoped<ICrmRepository, EfCrmRepository>();
        services.AddScoped<IPlatformManagementRepository, EfPlatformManagementRepository>();
        services.AddScoped<ISubscriptionBillingRepository, EfSubscriptionBillingRepository>();
        services.AddScoped<ITenantSettingsRepository, EfTenantSettingsRepository>();
        services.AddScoped<INcfSequenceRepository, EfNcfSequenceRepository>();
        services.AddScoped<IElectronicFiscalProfileRepository, EfElectronicFiscalProfileRepository>();
        services.AddScoped<IElectronicFiscalSequenceRepository, EfElectronicFiscalSequenceRepository>();
        services.AddScoped<IElectronicFiscalDocumentRepository, EfElectronicFiscalDocumentRepository>();
        services.AddScoped<IDgiiIncomingFiscalDocumentRepository, EfDgiiIncomingFiscalDocumentRepository>();
        services.AddScoped<IElectronicFiscalCertificationRepository, EfElectronicFiscalCertificationRepository>();
        services.AddSingleton<ISecretProtector, DataProtectionSecretProtector>();
        services.AddSingleton<DgiiElectronicFiscalXmlValidator>();
        services.AddSingleton<IDgiiConsumerInvoiceXmlBuilder, DgiiConsumerInvoiceXmlBuilder>();
        services.AddSingleton<IDgiiElectronicCreditNoteXmlBuilder, DgiiElectronicCreditNoteXmlBuilder>();
        services.AddSingleton<IDgiiElectronicFiscalAcknowledgementBuilder, DgiiElectronicFiscalAcknowledgementBuilder>();
        services.AddSingleton<IDgiiIncomingFiscalDocumentParser, DgiiIncomingFiscalDocumentParser>();
        services.AddSingleton<IDgiiIncomingFiscalSignatureVerifier, DgiiIncomingFiscalSignatureVerifier>();
        services.AddSingleton<IDgiiElectronicFiscalRepresentationBuilder, DgiiElectronicFiscalRepresentationBuilder>();
        services.AddSingleton<IElectronicFiscalLocationCatalog, DgiiElectronicFiscalLocationCatalog>();
        services.AddScoped<IReportFavoriteRepository, EfReportFavoriteRepository>();
        services.AddScoped<IDashboardWidgetPreferenceRepository, EfDashboardWidgetPreferenceRepository>();
        services.AddScoped<IExpenseRepository, EfExpenseRepository>();
        services.AddScoped<IExpenseApprovalRepository, EfExpenseApprovalRepository>();
        services.AddScoped<IRecurringExpenseRepository, EfRecurringExpenseRepository>();
        services.AddScoped<ITenantWorkspaceRepository, EfTenantWorkspaceRepository>();
        services.AddScoped<ITenantUserRepository, EfTenantUserRepository>();
        services.AddScoped<ITenantRoleRepository, EfTenantRoleRepository>();
        services.AddScoped<ICustomerTagRepository, EfCustomerTagRepository>();
        services.AddScoped<ICustomerSegmentRepository, EfCustomerSegmentRepository>();
        services.AddScoped<IPosRegisterRepository, EfPosRegisterRepository>();
        services.AddScoped<IPosOfflineDeviceRepository, EfPosOfflineDeviceRepository>();
        services.AddScoped<IWarehouseRepository, EfWarehouseRepository>();
        services.AddScoped<IPosPaymentMethodRepository, EfPosPaymentMethodRepository>();
        services.AddScoped<ITaxProfileRepository, EfTaxProfileRepository>();
        services.AddScoped<IProductCategoryRepository, EfProductCategoryRepository>();
        services.AddScoped<IAccountingRepository, EfAccountingRepository>();
        services.AddScoped<IAnnualClosingReader, EfAccountingRepository>();
        services.AddScoped<IBudgetRepository, EfBudgetRepository>();
        services.AddScoped<IAccountingPeriodRepository, EfAccountingPeriodRepository>();
        services.AddScoped<ICostCenterRepository, EfCostCenterRepository>();
        services.AddScoped<IBankingRepository, EfBankingRepository>();
        services.AddScoped<IReportTemplateRepository, EfReportTemplateRepository>();
        services.AddScoped<ITenantOnboardingService, TenantOnboardingService>();
        services.AddScoped<IAccountEmailSender, SmtpAccountEmailSender>();
        services.AddScoped<ITenantAccessGuard, TenantAccessGuard>();
        services.AddSingleton<IBusinessClock>(_ => new SystemBusinessClock(businessTimeZone));
        return services;
    }
}
