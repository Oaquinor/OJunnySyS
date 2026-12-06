using OJunnySyS.Domain.Features.CustomFields;

namespace OJunnySyS.Application.Contracts;

public sealed record CustomFieldDefinitionDto(Guid Id, CustomFieldEntityType EntityType, string Code, string Name,
    CustomFieldDataType DataType, bool IsRequired, IReadOnlyList<string> Options, bool IsActive, long Revision);

public sealed record CustomFieldValueDto(Guid DefinitionId, string Code, string Name, CustomFieldDataType DataType,
    bool IsRequired, IReadOnlyList<string> Options, string Value, long? Revision);

public sealed record CreateCustomFieldDefinitionRequest(CustomFieldEntityType EntityType, string Name,
    CustomFieldDataType DataType, bool IsRequired, IReadOnlyList<string>? Options = null);

public sealed record SaveCustomFieldValueRequest(Guid DefinitionId, string Value, long? ExpectedRevision);

public static class CustomFieldMappings
{
    public static CustomFieldDefinitionDto ToDto(this CustomFieldDefinition definition) => new(definition.Id,
        definition.EntityType, definition.Code, definition.Name, definition.DataType, definition.IsRequired,
        definition.Options, definition.IsActive, definition.Revision);
}
