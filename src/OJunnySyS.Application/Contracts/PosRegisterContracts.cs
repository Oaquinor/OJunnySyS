using OJunnySyS.Domain.Pos;

namespace OJunnySyS.Application.Contracts;

public sealed record PosRegisterPaymentDestinationDto(Guid PaymentMethodId, Guid BankAccountId);
public sealed record PosReceiptLayoutDto(int? PaperWidthMm = null, string? Design = null, bool? CompactLineSpacing = null, string? FontFamily = null, int? FontSize = null, int? MarginLeftMm = null, int? MarginRightMm = null, bool? ShowCustomer = null, bool? ShowSku = null, bool? ShowTax = null, bool? ShowUnitPrice = null, bool? ShowLineTotals = null);
public sealed record PosRegisterDto(Guid Id, string Code, string Name, Guid WarehouseId, bool IsActive, long Revision, DateTimeOffset CreatedAtUtc, Guid? DefaultSellerUserId = null, IReadOnlyList<Guid>? AllowedUserIds = null, Guid? DefaultPriceListId = null, IReadOnlyList<PosRegisterPaymentDestinationDto>? PaymentDestinations = null, string? SaleNumberPrefix = null, string? ReturnNumberPrefix = null, string? CashReceiptNumberPrefix = null, string? CashExpenseNumberPrefix = null, int NumberWidth = 6, long SaleNextNumber = 1, long ReturnNextNumber = 1, long CashReceiptNextNumber = 1, long CashExpenseNextNumber = 1, Guid? DefaultCostCenterId = null, string? ReceiptLegalName = null, string? ReceiptTaxIdentifier = null, string? ReceiptBusinessPhone = null, string? ReceiptBusinessAddress = null, string? ReceiptHeader = null, string? ReceiptFooter = null, PosReceiptLayoutDto? ReceiptLayout = null, Guid? DefaultPaymentMethodId = null);
public sealed record CreatePosRegisterRequest(string Code, string Name, Guid WarehouseId, Guid? DefaultSellerUserId = null, IReadOnlyList<Guid>? AllowedUserIds = null, Guid? DefaultPriceListId = null, IReadOnlyList<PosRegisterPaymentDestinationDto>? PaymentDestinations = null, string? SaleNumberPrefix = null, string? ReturnNumberPrefix = null, string? CashReceiptNumberPrefix = null, string? CashExpenseNumberPrefix = null, int? NumberWidth = null, Guid? DefaultCostCenterId = null, string? ReceiptLegalName = null, string? ReceiptTaxIdentifier = null, string? ReceiptBusinessPhone = null, string? ReceiptBusinessAddress = null, string? ReceiptHeader = null, string? ReceiptFooter = null, PosReceiptLayoutDto? ReceiptLayout = null, Guid? DefaultPaymentMethodId = null);
public sealed record UpdatePosRegisterRequest(string Name, Guid WarehouseId, long ExpectedRevision, Guid? DefaultSellerUserId = null, IReadOnlyList<Guid>? AllowedUserIds = null, Guid? DefaultPriceListId = null, IReadOnlyList<PosRegisterPaymentDestinationDto>? PaymentDestinations = null, string? SaleNumberPrefix = null, string? ReturnNumberPrefix = null, string? CashReceiptNumberPrefix = null, string? CashExpenseNumberPrefix = null, int? NumberWidth = null, Guid? DefaultCostCenterId = null, string? ReceiptLegalName = null, string? ReceiptTaxIdentifier = null, string? ReceiptBusinessPhone = null, string? ReceiptBusinessAddress = null, string? ReceiptHeader = null, string? ReceiptFooter = null, bool UpdateReceiptDetails = false, PosReceiptLayoutDto? ReceiptLayout = null, bool UpdateReceiptLayout = false, Guid? DefaultPaymentMethodId = null);
public sealed record SetPosRegisterActiveRequest(bool IsActive, long ExpectedRevision);

public static class PosRegisterMappings
{
    public static PosRegisterDto ToDto(this PosRegister register) =>
        new(register.Id, register.Code, register.Name, register.WarehouseId, register.IsActive, register.Revision, register.CreatedAtUtc, register.DefaultSellerUserId,
            register.AuthorizedUsers.Select(x => x.UserId).Order().ToArray(), register.DefaultPriceListId,
            register.PaymentDestinations.Select(x => new PosRegisterPaymentDestinationDto(x.PaymentMethodId, x.BankAccountId)).ToArray(),
            register.SaleNumberPrefix, register.ReturnNumberPrefix, register.CashReceiptNumberPrefix, register.CashExpenseNumberPrefix,
            register.NumberWidth, register.SaleNextNumber, register.ReturnNextNumber, register.CashReceiptNextNumber, register.CashExpenseNextNumber,
            register.DefaultCostCenterId, register.ReceiptLegalName, register.ReceiptTaxIdentifier, register.ReceiptBusinessPhone,
            register.ReceiptBusinessAddress, register.ReceiptHeader, register.ReceiptFooter, register.ReceiptLayout is null ? null : new PosReceiptLayoutDto(
                register.ReceiptLayout.PaperWidthMm, register.ReceiptLayout.Design, register.ReceiptLayout.CompactLineSpacing,
                register.ReceiptLayout.FontFamily, register.ReceiptLayout.FontSize, register.ReceiptLayout.MarginLeftMm,
                register.ReceiptLayout.MarginRightMm, register.ReceiptLayout.ShowCustomer, register.ReceiptLayout.ShowSku,
                register.ReceiptLayout.ShowTax, register.ReceiptLayout.ShowUnitPrice, register.ReceiptLayout.ShowLineTotals), register.DefaultPaymentMethodId);
}
