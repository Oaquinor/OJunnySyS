namespace OJunnySyS.Application.Contracts;

public sealed record TenantNavigationItemDto(string Href, string Label, string Icon, bool MatchExact = false);

public sealed record TenantNavigationModuleDto(
    string Key,
    string Label,
    string Description,
    string Icon,
    string EntryPath,
    IReadOnlyList<TenantNavigationItemDto> Items);
