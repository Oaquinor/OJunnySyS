using OJunnySyS.Application.Contracts;

namespace OJunnySyS.Application.Services;

/// <summary>Builds stable RI pages with the subtotals required on intermediate DGII pages.</summary>
public static class ElectronicFiscalRepresentationPageBuilder
{
    private const int PageCapacity = 20;
    private const int EstimatedCharactersPerLine = 28;

    public static IReadOnlyList<ElectronicFiscalRepresentationPageDto> Build(
        IReadOnlyList<ElectronicFiscalRepresentationLineDto> lines)
    {
        ArgumentNullException.ThrowIfNull(lines);
        if (lines.Count == 0) return [];

        var groups = new List<List<ElectronicFiscalRepresentationLineDto>>();
        var current = new List<ElectronicFiscalRepresentationLineDto>();
        var usedCapacity = 0;

        foreach (var line in lines)
        {
            var lineCapacity = Math.Max(1, (int)Math.Ceiling(line.Description.Length / (double)EstimatedCharactersPerLine));
            if (current.Count > 0 && usedCapacity + lineCapacity > PageCapacity)
            {
                groups.Add(current);
                current = [];
                usedCapacity = 0;
            }

            current.Add(line);
            usedCapacity += lineCapacity;
        }

        if (current.Count > 0) groups.Add(current);
        return groups.Select((pageLines, index) => new ElectronicFiscalRepresentationPageDto(
            index + 1,
            groups.Count,
            pageLines,
            pageLines.Where(x => x.BillingIndicator is 1 or 2 or 3).Sum(x => x.Value),
            pageLines.Where(x => x.BillingIndicator == 4).Sum(x => x.Value),
            pageLines.Sum(x => x.Tax),
            index == groups.Count - 1)).ToArray();
    }
}
