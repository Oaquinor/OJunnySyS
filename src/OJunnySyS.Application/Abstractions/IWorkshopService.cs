using OJunnySyS.Domain.Workshop;

namespace OJunnySyS.Application.Abstractions;

public sealed record WorkshopItem(Guid Id, string Label, decimal Price);
public sealed record WorkshopBoard(IReadOnlyList<WorkshopItem> Customers, IReadOnlyList<WorkshopItem> Products,
    IReadOnlyList<ServiceOrder> Orders, bool CanApprove, string Currency);
public interface IWorkshopService
{
    Task<WorkshopBoard> LoadAsync();
    Task ReceiveAsync(Guid key, Guid customer, string equipment, string issue);
    Task DiagnoseAsync(Guid id, string diagnosis);
    Task EstimateAsync(Guid id, string work, decimal labor, IReadOnlyList<ServicePart> parts);
    Task AuthorizeAsync(Guid id, string note);
    Task ReviewPartsAsync(Guid id, IReadOnlyDictionary<Guid, decimal> used, string reason);
    Task DeliverAsync(Guid id, string note);
}
