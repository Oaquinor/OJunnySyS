using OJunnySyS.Domain.Common;

namespace OJunnySyS.Domain.Restaurant;

[Flags]
public enum PrepStation { None = 0, Kitchen = 1, Bar = 2 }

public sealed class DiningOrder : TenantEntity
{
    private DiningOrder() { }
    public DiningOrder(Guid tenant, int table, Guid actor, string lines, PrepStation stations, decimal total) : base(tenant)
    {
        if (table is < 1 or > 999 || actor == Guid.Empty || string.IsNullOrWhiteSpace(lines) ||
            total <= 0 || stations == PrepStation.None || (stations & ~(PrepStation.Kitchen | PrepStation.Bar)) != 0)
            throw new DomainException("Revisa la mesa, los artículos y el importe de la comanda.");
        TableNumber = table;
        OccupiedTable = table;
        OpenedBy = actor;
        LinesJson = lines;
        Stations = stations;
        Total = total;
    }

    public int TableNumber { get; private set; }
    public int? OccupiedTable { get; private set; }
    public Guid OpenedBy { get; private set; }
    public string LinesJson { get; private set; } = "";
    public decimal Total { get; private set; }
    public PrepStation Stations { get; private set; }
    public PrepStation Ready { get; private set; }
    public Guid? SaleId { get; private set; }
    public Guid? ClosedBy { get; private set; }
    public string? Cancellation { get; private set; }
    public long Revision { get; private set; }

    public void CheckRevision(long expected)
    {
        RequireOpen();
        if (Revision != expected)
            throw new DomainException("Otra sesión modificó la mesa. Actualiza las mesas y revisa la cuenta antes de continuar.");
    }

    public void Append(long expected, string lines, PrepStation pending, decimal added)
    {
        CheckRevision(expected);
        if (added <= 0 || string.IsNullOrWhiteSpace(lines) || pending == PrepStation.None ||
            (pending & ~(PrepStation.Bar | PrepStation.Kitchen)) != 0)
            throw new DomainException("Revisa el importe y la estación de los consumos.");
        LinesJson = lines;
        Total += added;
        Stations |= pending;
        Ready &= ~pending;
        Revision++;
        MarkUpdated();
    }

    public void MoveTo(int destination)
    {
        RequireOpen();
        if (destination is < 1 or > 999 || destination == TableNumber)
            throw new DomainException("Elige otra mesa entre 1 y 999.");
        TableNumber = destination;
        OccupiedTable = destination;
        Revision++;
        MarkUpdated();
    }

    public void MarkReady(PrepStation station)
    {
        RequireOpen();
        if (station is not (PrepStation.Kitchen or PrepStation.Bar) || !Stations.HasFlag(station))
            throw new DomainException("La estación no corresponde a esta comanda.");
        if (Ready.HasFlag(station)) return;
        Ready |= station;
        Revision++;
        MarkUpdated();
    }

    public void RecordPreparation(PrepStation station, string updatedLines, bool stationComplete)
    {
        RequireOpen();
        if (station is not (PrepStation.Kitchen or PrepStation.Bar) || !Stations.HasFlag(station) ||
            string.IsNullOrWhiteSpace(updatedLines) || Ready.HasFlag(station))
            throw new DomainException("La preparación ya se completó o no corresponde a esta comanda.");
        LinesJson = updatedLines;
        if (stationComplete) Ready |= station;
        Revision++;
        MarkUpdated();
    }

    public void RecordPayment(Guid sale, Guid actor, decimal amount, string updatedLines)
    {
        RequireOpen();
        if (Ready != Stations || sale == Guid.Empty || actor == Guid.Empty ||
            amount <= 0 || amount > Total || string.IsNullOrWhiteSpace(updatedLines))
            throw new DomainException("Revisa los artículos listos y el importe pendiente.");
        LinesJson = updatedLines;
        if (amount == Total)
        {
            Settle(sale, actor, amount);
            return;
        }
        Total -= amount;
        Revision++;
        MarkUpdated();
    }

    private void Settle(Guid sale, Guid actor, decimal total)
    {
        RequireOpen();
        if (Ready != Stations || sale == Guid.Empty || total != Total)
            throw new DomainException("La preparación o el importe de la mesa no coincide.");
        SaleId = sale;
        Close(actor);
    }

    public void Cancel(Guid actor, string reason)
    {
        RequireOpen();
        if (reason.Trim().Length is < 5 or > 180) throw new DomainException("Indica un motivo de 5 a 180 caracteres.");
        Cancellation = reason.Trim();
        Close(actor);
    }

    private void RequireOpen()
    {
        if (OccupiedTable is null) throw new DomainException("Esta cuenta ya se cerró. Actualiza las mesas.");
    }

    private void Close(Guid actor)
    {
        ClosedBy = actor;
        OccupiedTable = null;
        Revision++;
        MarkUpdated();
    }
}
