using OJunnySyS.Application.Contracts;
using OJunnySyS.Domain.Features.CustomFields;

namespace OJunnySyS.Application.Abstractions;

public interface ICustomFieldRepository
{
    Task<IReadOnlyList<CustomFieldDefinition>> GetDefinitionsAsync(CustomFieldEntityType? entityType,
        bool includeInactive, CancellationToken cancellationToken = default);
    Task<CustomFieldDefinition> CreateDefinitionAsync(CreateCustomFieldDefinitionRequest request,
        CancellationToken cancellationToken = default);
    Task<CustomFieldDefinition> SetDefinitionActiveAsync(Guid definitionId, bool isActive, long expectedRevision,
        CancellationToken cancellationToken = default);
    Task<IReadOnlyList<CustomFieldValueDto>> GetValuesAsync(CustomFieldEntityType entityType, Guid recordId,
        CancellationToken cancellationToken = default);
    Task SaveValuesAsync(CustomFieldEntityType entityType, Guid recordId,
        IReadOnlyList<SaveCustomFieldValueRequest> values, CancellationToken cancellationToken = default);
}
