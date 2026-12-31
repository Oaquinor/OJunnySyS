using OJunnySyS.Domain.Crm;

namespace OJunnySyS.Web.Components.Pages;

internal static class CrmActivityIcon
{
    public static string For(CrmActivityKind kind) => kind switch
    {
        CrmActivityKind.Call => "phone",
        CrmActivityKind.Email => "envelope",
        CrmActivityKind.Meeting => "calendar",
        CrmActivityKind.Task => "check",
        _ => "edit"
    };
}
