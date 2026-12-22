using System.Globalization;

namespace OJunnySyS.Web.Presentation;

public static class DashboardReportLinks
{
    public static string SalesPeriod(DateOnly from, DateOnly to) =>
        $"/app/reports?from={from.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}&to={to.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}";

    public static bool TryParseSalesPeriod(string? from, string? to, out DateOnly fromDate, out DateOnly toDate)
    {
        fromDate = default;
        toDate = default;
        if (!DateOnly.TryParseExact(from, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsedFrom) ||
            !DateOnly.TryParseExact(to, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsedTo) ||
            parsedTo < parsedFrom || parsedTo.DayNumber - parsedFrom.DayNumber >= 366)
            return false;

        fromDate = parsedFrom;
        toDate = parsedTo;
        return true;
    }
}
