using OJunnySyS.Domain.Common;

namespace OJunnySyS.Domain.RealEstate;

public enum ListingIntent { Sale, Rent }

public sealed class PropertyListing : TenantEntity
{
    private PropertyListing() { }

    public PropertyListing(Guid tenantId, string code, string title, string location, ListingIntent intent, decimal askingPrice) : base(tenantId)
    {
        Code = Required(code, 32).ToUpperInvariant();
        Title = Required(title, 160);
        Location = Required(location, 240);
        if (!Enum.IsDefined(intent) || askingPrice <= 0m || askingPrice > 999999999999m
            || askingPrice != decimal.Round(askingPrice, 2))
            throw new DomainException("Selecciona el tipo e indica un importe positivo con hasta dos decimales.");
        Intent = intent;
        AskingPrice = askingPrice;
    }

    public string Code { get; private set; } = "";
    public string Title { get; private set; } = "";
    public string Location { get; private set; } = "";
    public ListingIntent Intent { get; private set; }
    public decimal AskingPrice { get; private set; }
    public bool IsAvailable { get; private set; } = true;
    public Guid? VisitCustomerId { get; private set; }
    public DateOnly? VisitDate { get; private set; }
    public int? VisitMinute { get; private set; }
    public TimeOnly? VisitTime => VisitMinute is { } value ? new TimeOnly(value / 60, value % 60) : null;
    public long Revision { get; private set; }

    public void SetAvailability(bool available)
    {
        if (!available && VisitCustomerId is not null)
            throw new DomainException("Cierra la visita pendiente antes de retirar el inmueble.");
        if (IsAvailable == available) return;
        IsAvailable = available;
        Revision++;
    }

    public void ScheduleVisit(Guid customerId, DateOnly date, TimeOnly time, DateTime localNow)
    {
        if (!IsAvailable || VisitCustomerId is not null)
            throw new DomainException("El inmueble no está disponible o ya tiene una visita pendiente.");
        if (customerId == Guid.Empty || date.ToDateTime(time) <= localNow)
            throw new DomainException("Selecciona un cliente activo y una fecha y hora futuras.");
        VisitCustomerId = customerId;
        VisitDate = date;
        VisitMinute = time.Hour * 60 + time.Minute;
        Revision++;
    }

    public void ClearVisit()
    {
        if (VisitCustomerId is null) throw new DomainException("No hay visita pendiente.");
        VisitCustomerId = null;
        VisitDate = null;
        VisitMinute = null;
        Revision++;
    }

    private static string Required(string text, int max) => string.IsNullOrWhiteSpace(text) || text.Trim().Length > max
        ? throw new DomainException($"Completa el dato requerido con un máximo de {max} caracteres.") : text.Trim();
}
