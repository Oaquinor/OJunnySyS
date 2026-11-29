using OJunnySyS.Domain.Audit;

namespace OJunnySyS.Application.Contracts;

public sealed record AuditLogFilter(int Page = 1, int PageSize = 50, string? EntityType = null,
    AuditAction? Action = null, Guid? ActorUserId = null, DateTimeOffset? FromUtc = null, DateTimeOffset? ToUtc = null);

public sealed record AuditLogEntryDto(Guid Id, Guid? ActorUserId, string ActorName, AuditAction Action,
    string EntityType, Guid EntityId, DateTimeOffset OccurredAtUtc, string? CorrelationId, IReadOnlyList<string> ChangedFields);

public sealed record AuditLogPageDto(IReadOnlyList<AuditLogEntryDto> Items, int Page, int PageSize, int TotalCount);
