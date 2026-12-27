using System.Text.Json;
using OJunnySyS.Domain.Common;

namespace OJunnySyS.Domain.Workshop;

public enum ServiceStage { Received, Diagnosed, Estimated, Authorized, Delivered }

public sealed record ServicePart(Guid ProductId, string Label, decimal Units, decimal Price)
{
    public decimal Total => decimal.Round(Units * Price, 2, MidpointRounding.AwayFromZero);
}

public sealed record PartsReview(Guid Actor, DateTimeOffset Recorded, string Reason, Dictionary<Guid, decimal> Used);

public sealed class ServiceOrder : TenantEntity
{
    private ServiceOrder() { }
    public ServiceOrder(Guid tenant, Guid key, Guid customer, string name, string equipment,
        string issue, Guid actor) : base(tenant)
    {
        if (key == Guid.Empty || customer == Guid.Empty || actor == Guid.Empty)
            throw new DomainException("Revisa los datos de recepción.");
        Id = key;
        CustomerId = customer;
        CustomerName = Required(name, 300);
        Equipment = Required(equipment, 180);
        Issue = Required(issue, 500);
        ReceivedBy = actor;
    }

    public Guid CustomerId { get; private set; }
    public string CustomerName { get; private set; } = "";
    public string Equipment { get; private set; } = "";
    public string Issue { get; private set; } = "";
    public Guid ReceivedBy { get; private set; }
    public string? Diagnosis { get; private set; }
    public string? Work { get; private set; }
    public decimal Labor { get; private set; }
    public string PartsJson { get; private set; } = "[]";
    public ServicePart[] Parts() => JsonSerializer.Deserialize<ServicePart[]>(PartsJson)!;
    public decimal Total => Labor + Parts().Sum(x => x.Total);
    public ServiceStage Stage { get; private set; }
    public Guid? AuthorizedBy { get; private set; }
    public DateTimeOffset? AuthorizedAt { get; private set; }
    public string? Approval { get; private set; }
    public Guid? DeliveredBy { get; private set; }
    public DateTimeOffset? DeliveredAt { get; private set; }
    public string? Delivery { get; private set; }
    public string Number => $"OT-{Id.ToString("N")[..10].ToUpperInvariant()}";

    private static string Required(string text, int limit) =>
        string.IsNullOrWhiteSpace(text) || text.Trim().Length > limit
            ? throw new DomainException($"Completa el texto requerido con hasta {limit} caracteres.") : text.Trim();

    private void Require(ServiceStage current)
    {
        if (Stage != current) throw new DomainException("La orden cambió de etapa. Actualiza el listado.");
    }

    public void Diagnose(string diagnosis)
    {
        Require(ServiceStage.Received);
        Diagnosis = Required(diagnosis, 1000);
        Stage = ServiceStage.Diagnosed;
        MarkUpdated();
    }

    public void Estimate(string work, decimal labor, IReadOnlyList<ServicePart> parts)
    {
        Require(ServiceStage.Diagnosed);
        if (labor is < 0 or > 9999999999.99m || decimal.Round(labor, 2) != labor ||
            parts.Count > 100 || parts.Select(x => x.ProductId).Distinct().Count() != parts.Count)
            throw new DomainException("Revisa la mano de obra y los repuestos repetidos.");
        foreach (var line in parts)
        {
            InventoryQuantity.Validate(line.Units);
            if (line.ProductId == Guid.Empty || line.Units <= 0 || line.Price < 0)
                throw new DomainException("Revisa el precio y la cantidad de repuestos.");
        }
        if (labor + parts.Sum(x => x.Total) is <= 0 or > 999999999999.99m)
            throw new DomainException("El presupuesto debe tener un importe válido.");
        Work = Required(work, 500);
        Labor = labor;
        PartsJson = JsonSerializer.Serialize(parts);
        Stage = ServiceStage.Estimated;
        MarkUpdated();
    }

    public void Authorize(Guid actor, string note, DateTimeOffset now)
    {
        Require(ServiceStage.Estimated);
        if (actor == Guid.Empty) throw new DomainException("Usuario no disponible.");
        Approval = Required(note, 500);
        AuthorizedBy = actor;
        AuthorizedAt = now;
        Stage = ServiceStage.Authorized;
        MarkUpdated();
    }

    public string? PartsReviewJson { get; private set; }
    public PartsReview? Review() => PartsReviewJson == null ? null : JsonSerializer.Deserialize<PartsReview>(PartsReviewJson);

    public void ReviewParts(Guid actor, DateTimeOffset now, string reason, IReadOnlyDictionary<Guid, decimal> used)
    {
        Require(ServiceStage.Authorized);
        var parts = Parts();
        if (PartsReviewJson != null || actor == Guid.Empty || parts.Length == 0 || used.Count != parts.Length)
            throw new DomainException("Revisa la orden y actualiza el listado antes de continuar.");
        foreach (var part in parts)
        {
            if (!used.TryGetValue(part.ProductId, out var units) || units < 0)
                throw new DomainException("Indica la cantidad utilizada para cada repuesto.");
            InventoryQuantity.Validate(units);
        }
        PartsReviewJson = JsonSerializer.Serialize(new PartsReview(actor, now, Required(reason, 500), new(used)));
        MarkUpdated();
    }

    public void Deliver(Guid actor, string note, DateTimeOffset now)
    {
        Require(ServiceStage.Authorized);
        if (actor == Guid.Empty) throw new DomainException("Usuario no disponible.");
        Delivery = Required(note, 500);
        DeliveredBy = actor;
        DeliveredAt = now;
        Stage = ServiceStage.Delivered;
        MarkUpdated();
    }
}
