using OJunnySyS.Domain.Sales;

namespace OJunnySyS.Application.Abstractions;

public sealed record DeliveryView(string Company, string SaleNumber, string Customer,
    DeliveryItem[] Items, DeliveryNote? Note, bool CanManage, string? Blocked);

public interface IDeliveryService
{
    Task<DeliveryView> LoadAsync(Guid saleId);
    Task IssueAsync(Guid saleId, string destination);
    Task ReceiveAsync(Guid saleId, string recipient);
}
