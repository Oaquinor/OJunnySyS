using OJunnySyS.Domain.RealEstate;

namespace OJunnySyS.Application.Abstractions;

public sealed record VisitContact(Guid Id, string Name);
public sealed record PropertyCard(PropertyListing Property, string? Visitor);
public sealed record PropertyBoard(IReadOnlyList<PropertyCard> Properties, IReadOnlyList<VisitContact> Contacts, string Currency, bool HasMore);

public interface IPropertyService
{
    Task<PropertyBoard> LoadAsync(string? query);
    Task RegisterAsync(string code, string title, string location, ListingIntent intent, decimal amount);
    Task SetAvailabilityAsync(Guid id, long revision, bool available);
    Task ScheduleVisitAsync(Guid id, long revision, Guid customerId, DateOnly date, TimeOnly time);
    Task ClearVisitAsync(Guid id, long revision);
}
