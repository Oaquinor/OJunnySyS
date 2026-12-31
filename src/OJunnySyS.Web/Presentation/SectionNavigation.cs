using Microsoft.AspNetCore.Components;

namespace OJunnySyS.Web.Presentation;

public static class SectionNavigation
{
    // La base HTML apunta a la raíz. Mantener ruta y consulta al saltar a una sección.
    public static string SectionHref(this NavigationManager navigation, string id) =>
        navigation.Uri.Split('#', 2)[0] + "#" + Uri.EscapeDataString(id);
}
