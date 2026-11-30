using OJunnySyS.Domain.Pos;
using OJunnySyS.Application.Contracts;

namespace OJunnySyS.Application.Abstractions;

public interface IPosRegisterRepository
{
    Task<IReadOnlyList<PosRegister>> GetRegistersAsync(bool includeInactive, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<PosRegister>> GetAccessibleRegistersAsync(CancellationToken cancellationToken = default);
    Task<PosRegister> CreateRegisterAsync(string code, string name, Guid warehouseId, Guid? defaultSellerUserId = null, IReadOnlyCollection<Guid>? allowedUserIds = null, Guid? defaultPriceListId = null, IReadOnlyCollection<PosRegisterPaymentDestinationDto>? paymentDestinations = null, string? saleNumberPrefix = null, string? returnNumberPrefix = null, string? cashReceiptNumberPrefix = null, string? cashExpenseNumberPrefix = null, int? numberWidth = null, Guid? defaultCostCenterId = null, string? receiptLegalName = null, string? receiptTaxIdentifier = null, string? receiptBusinessPhone = null, string? receiptBusinessAddress = null, string? receiptHeader = null, string? receiptFooter = null, PosReceiptLayoutDto? receiptLayout = null, CancellationToken cancellationToken = default, Guid? defaultPaymentMethodId = null);
    Task<PosRegister> UpdateRegisterAsync(Guid id, string name, Guid warehouseId, long expectedRevision, Guid? defaultSellerUserId = null, IReadOnlyCollection<Guid>? allowedUserIds = null, Guid? defaultPriceListId = null, IReadOnlyCollection<PosRegisterPaymentDestinationDto>? paymentDestinations = null, string? saleNumberPrefix = null, string? returnNumberPrefix = null, string? cashReceiptNumberPrefix = null, string? cashExpenseNumberPrefix = null, int? numberWidth = null, Guid? defaultCostCenterId = null, string? receiptLegalName = null, string? receiptTaxIdentifier = null, string? receiptBusinessPhone = null, string? receiptBusinessAddress = null, string? receiptHeader = null, string? receiptFooter = null, bool updateReceiptDetails = false, PosReceiptLayoutDto? receiptLayout = null, bool updateReceiptLayout = false, CancellationToken cancellationToken = default, Guid? defaultPaymentMethodId = null);
    Task<PosRegister> SetRegisterActiveAsync(Guid id, bool isActive, long expectedRevision, CancellationToken cancellationToken = default);
}
