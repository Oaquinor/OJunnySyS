using OJunnySyS.Application.Contracts;
using OJunnySyS.Domain.Crm;

namespace OJunnySyS.Web.Presentation;

/// <summary>Prepares an editable suggestion. It never persists a CRM activity.</summary>
public sealed record CrmFollowUp(string Subject, string Details, DateOnly Due, Guid? Assignee)
{
    public static CrmFollowUp Prepare(OpportunityDto item, DateOnly today, IReadOnlyList<TenantMemberDto> team)
    {
        var prefix = item.Stage switch
        {
            OpportunityStage.Qualification => "Confirmar necesidades",
            OpportunityStage.Proposal => "Revisar propuesta",
            OpportunityStage.Negotiation => "Acordar próximos pasos",
            OpportunityStage.Won => "Coordinar entrega",
            OpportunityStage.Lost => "Revisar motivos",
            _ => "Seguimiento"
        };
        var due = item.ExpectedCloseDate is { } close && close <= today ? today : today.AddDays(1);
        var context = item.ExpectedCloseDate is { } date
            ? $"{item.Title} · Cierre previsto {date:dd/MM/yyyy}" : item.Title;
        if (!string.IsNullOrWhiteSpace(item.Description)) context += "\n" + item.Description;
        var assignee = team.Any(x => x.Id == item.AssignedToUserId) ? item.AssignedToUserId : null;
        return new(Clip($"{prefix} · {item.Title}", 160), Clip(context, 2000), due, assignee);
    }

    private static string Clip(string text, int limit)
    {
        if (text.Length <= limit) return text;
        var end = limit - 1;
        if (char.IsHighSurrogate(text[end - 1])) end--;
        return text[..end].TrimEnd() + "…";
    }

    public static async Task<CrmActivityDto?> FindOpenAsync(Guid customerId, Guid? opportunityId, Guid? taskId,
        Func<int, Task<CrmActivityPageDto>> loadPage)
    {
        if (customerId == Guid.Empty || (opportunityId is null) == (taskId is null)) return null;
        for (var page = 1; ; page++)
        {
            var rows = await loadPage(page);
            var found = rows.Items.FirstOrDefault(x => x.CustomerId == customerId && x.Kind == CrmActivityKind.Task
                && !x.IsCompleted && (taskId.HasValue ? x.Id == taskId : x.OpportunityId == opportunityId));
            if (found is not null) return found;
            if (rows.Page < page || rows.Items.Count == 0 || (long)rows.Page * rows.PageSize >= rows.TotalCount)
                return null;
        }
    }
}
