using System.Text.Json;
using OJunnySyS.Domain.Common;

namespace OJunnySyS.Domain.Sales;

public sealed record DeliveryItem(string Sku, string Name, decimal Quantity);

public sealed class DeliveryNote : TenantEntity
{
    private DeliveryNote() { }

    public DeliveryNote(Sale sale, string destination, Guid actor, DateTimeOffset now) : base(sale.TenantId)
    {
        if (actor == Guid.Empty || sale.Status != SaleStatus.Completed || sale.Lines.Count == 0)
            throw new DomainException("La venta no está disponible para entrega.");
        SaleId = sale.Id;
        SaleNumber = sale.Number;
        Customer = sale.CustomerName;
        Destination = Required(destination, 300);
        IssuedBy = actor;
        IssuedAtUtc = now;
        ItemsJson = JsonSerializer.Serialize(sale.Lines.Select(x => new DeliveryItem(x.Sku, x.ProductName, x.Quantity)));
    }

    public string Number => $"CD-{SaleNumber}";
    public Guid SaleId { get; private set; }
    public string SaleNumber { get; private set; } = "";
    public string Customer { get; private set; } = "";
    public string Destination { get; private set; } = "";
    public Guid IssuedBy { get; private set; }
    public DateTimeOffset IssuedAtUtc { get; private set; }
    public string ItemsJson { get; private set; } = "";
    public DeliveryItem[] Items() => JsonSerializer.Deserialize<DeliveryItem[]>(ItemsJson)!;
    public string? Recipient { get; private set; }
    public Guid? ConfirmedBy { get; private set; }
    public DateTimeOffset? ReceivedAtUtc { get; private set; }

    public void Receive(string recipient, Guid actor, DateTimeOffset now)
    {
        if (ReceivedAtUtc.HasValue || actor == Guid.Empty || now < IssuedAtUtc)
            throw new DomainException("No se puede confirmar la entrega.");
        Recipient = Required(recipient, 120);
        ConfirmedBy = actor;
        ReceivedAtUtc = now;
        MarkUpdated();
    }

    private static string Required(string value, int max)
    {
        if (string.IsNullOrWhiteSpace(value) || value.Trim().Length > max || value.Any(char.IsControl))
            throw new DomainException($"Escribe un valor válido de hasta {max} caracteres.");
        return value.Trim();
    }
}
