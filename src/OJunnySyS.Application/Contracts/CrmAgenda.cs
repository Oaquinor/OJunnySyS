using OJunnySyS.Application.Abstractions;

namespace OJunnySyS.Application.Contracts;

public enum CrmDueWindow { All, Overdue, Today, NextSevenDays, Unscheduled }

public sealed record CrmAgendaFilter(DateTimeOffset? FromUtc, DateTimeOffset? BeforeUtc, bool Unscheduled)
{
    public static CrmAgendaFilter For(CrmDueWindow window, DateOnly day, IBusinessClock clock)
    {
        var (start, end) = clock.GetUtcRange(day, day);
        return window switch
        {
            CrmDueWindow.Overdue => new(null, start, false),
            CrmDueWindow.Today => new(start, end, false),
            CrmDueWindow.NextSevenDays => new(end, clock.GetUtcRange(day.AddDays(1), day.AddDays(7)).EndUtc, false),
            CrmDueWindow.Unscheduled => new(null, null, true),
            CrmDueWindow.All => new(null, null, false),
            _ => throw new ArgumentOutOfRangeException(nameof(window))
        };
    }
}
