using System.Globalization;
using OJunnySyS.Application.Abstractions;
using OJunnySyS.Application.Contracts;
using OJunnySyS.Domain.Common;
using OJunnySyS.Domain.Features.CustomFields;

namespace OJunnySyS.Application.Services;

public sealed class CustomFieldService(ICustomFieldRepository repository, ITenantContext tenantContext)
{
    public async Task<IReadOnlyList<CustomFieldDefinitionDto>> GetDefinitionsAsync(CustomFieldEntityType? entityType = null,
        bool includeInactive = true, CancellationToken cancellationToken = default) =>
        (await repository.GetDefinitionsAsync(entityType, includeInactive, cancellationToken)).Select(x => x.ToDto()).ToArray();

    public async Task<CustomFieldDefinitionDto> CreateDefinitionAsync(CreateCustomFieldDefinitionRequest request,
        CancellationToken cancellationToken = default)
    {
        ValidateRequest(request);
        return (await repository.CreateDefinitionAsync(request, cancellationToken)).ToDto();
    }

    public async Task<CustomFieldDefinitionDto> SetDefinitionActiveAsync(Guid id, bool isActive, long expectedRevision,
        CancellationToken cancellationToken = default) =>
        (await repository.SetDefinitionActiveAsync(id, isActive, expectedRevision, cancellationToken)).ToDto();

    public Task<IReadOnlyList<CustomFieldValueDto>> GetValuesAsync(CustomFieldEntityType entityType, Guid recordId,
        CancellationToken cancellationToken = default)
    {
        if (!Enum.IsDefined(entityType) || recordId == Guid.Empty) throw new DomainException("El registro para consultar sus atributos no es válido.");
        return repository.GetValuesAsync(entityType, recordId, cancellationToken);
    }

    public Task SaveValuesAsync(CustomFieldEntityType entityType, Guid recordId,
        IReadOnlyList<SaveCustomFieldValueRequest> values, CancellationToken cancellationToken = default)
    {
        if (!Enum.IsDefined(entityType) || recordId == Guid.Empty) throw new DomainException("El registro para guardar sus atributos no es válido.");
        if (tenantContext.CurrentUserId is null) throw new DomainException("Inicia sesión para guardar atributos personalizados.");
        if (values is null || values.Count > 100 || values.Any(x => x.DefinitionId == Guid.Empty)
            || values.Select(x => x.DefinitionId).Distinct().Count() != values.Count)
            throw new DomainException("La lista de atributos no es válida.");
        return SaveValuesCoreAsync(entityType, recordId, values, cancellationToken);
    }

    private async Task SaveValuesCoreAsync(CustomFieldEntityType entityType, Guid recordId,
        IReadOnlyList<SaveCustomFieldValueRequest> values, CancellationToken cancellationToken)
    {
        var definitions = await repository.GetDefinitionsAsync(entityType, includeInactive: false, cancellationToken);
        var definitionById = definitions.ToDictionary(x => x.Id);
        if (values.Any(x => !definitionById.ContainsKey(x.DefinitionId)))
            throw new DomainException("Uno o más atributos ya no están activos para este tipo de registro.");

        var supplied = values.ToDictionary(x => x.DefinitionId);
        foreach (var definition in definitions)
        {
            var value = supplied.GetValueOrDefault(definition.Id)?.Value?.Trim() ?? string.Empty;
            if (definition.IsRequired && value.Length == 0)
                throw new DomainException($"Completa el atributo obligatorio «{definition.Name}».");
            if (value.Length > 0) ValidateValue(definition, value);
        }

        await repository.SaveValuesAsync(entityType, recordId, values, cancellationToken);
    }

    private static void ValidateRequest(CreateCustomFieldDefinitionRequest request)
    {
        if (request is null || !Enum.IsDefined(request.EntityType) || !Enum.IsDefined(request.DataType))
            throw new DomainException("Selecciona un registro y tipo de atributo válidos.");
        _ = new CustomFieldDefinition(Guid.NewGuid(), request.EntityType, request.Name, request.DataType,
            request.IsRequired, request.Options);
    }

    private static void ValidateValue(CustomFieldDefinition definition, string value)
    {
        switch (definition.DataType)
        {
            case CustomFieldDataType.Text:
                if (value.Length > 2000) throw new DomainException($"El atributo «{definition.Name}» supera 2,000 caracteres.");
                break;
            case CustomFieldDataType.Number:
                if (!decimal.TryParse(value, NumberStyles.Float,
                        CultureInfo.InvariantCulture, out _))
                    throw new DomainException($"El atributo «{definition.Name}» debe contener un número válido con punto decimal.");
                break;
            case CustomFieldDataType.Date:
                if (!DateOnly.TryParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out _))
                    throw new DomainException($"El atributo «{definition.Name}» debe contener una fecha válida.");
                break;
            case CustomFieldDataType.Boolean:
                if (value is not ("true" or "false")) throw new DomainException($"El atributo «{definition.Name}» debe ser verdadero o falso.");
                break;
            case CustomFieldDataType.Choice:
                if (!definition.Options.Contains(value, StringComparer.Ordinal))
                    throw new DomainException($"Selecciona una opción válida para «{definition.Name}».");
                break;
            default:
                throw new DomainException("El tipo de atributo no está admitido.");
        }
    }
}
