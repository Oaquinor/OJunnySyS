using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using OJunnySyS.Domain.Common;

namespace OJunnySyS.Domain.Features.CustomFields;

public enum CustomFieldEntityType { Customer, Product, Supplier }
public enum CustomFieldDataType { Text, Number, Date, Boolean, Choice }

public sealed class CustomFieldDefinition : TenantEntity
{
    private CustomFieldDefinition() { }

    public CustomFieldDefinition(Guid tenantId, CustomFieldEntityType entityType, string name,
        CustomFieldDataType dataType, bool isRequired, IReadOnlyCollection<string>? options = null) : base(tenantId)
    {
        if (!Enum.IsDefined(entityType) || !Enum.IsDefined(dataType)) throw new DomainException("El tipo de atributo no es válido.");
        EntityType = entityType;
        Name = NormalizeName(name);
        Code = CreateCode(Name);
        DataType = dataType;
        IsRequired = isRequired;
        OptionsJson = SerializeOptions(dataType, options);
        IsActive = true;
    }

    public CustomFieldEntityType EntityType { get; private set; }
    public string Code { get; private set; } = string.Empty;
    public string Name { get; private set; } = string.Empty;
    public CustomFieldDataType DataType { get; private set; }
    public bool IsRequired { get; private set; }
    public string? OptionsJson { get; private set; }
    public bool IsActive { get; private set; }
    public long Revision { get; private set; }

    public IReadOnlyList<string> Options => string.IsNullOrWhiteSpace(OptionsJson)
        ? []
        : JsonSerializer.Deserialize<string[]>(OptionsJson) ?? [];

    public void SetActive(bool active, long expectedRevision)
    {
        if (Revision != expectedRevision) throw new ConcurrencyConflictException("El atributo cambió en otra sesión. Recarga antes de continuar.");
        if (IsActive == active) return;
        IsActive = active;
        Revision = checked(Revision + 1);
        MarkUpdated();
    }

    private static string NormalizeName(string? name)
    {
        var value = name?.Trim() ?? string.Empty;
        if (value.Length is < 2 or > 80) throw new DomainException("El nombre del atributo debe tener entre 2 y 80 caracteres.");
        if (value.Any(char.IsControl)) throw new DomainException("El nombre del atributo contiene caracteres no válidos.");
        return value;
    }

    private static string CreateCode(string name)
    {
        var normalized = name.Normalize(NormalizationForm.FormD);
        var withoutMarks = new string(normalized.Where(c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark).ToArray());
        var code = Regex.Replace(withoutMarks.ToLowerInvariant(), "[^a-z0-9]+", "-").Trim('-');
        return code.Length is > 0 and <= 80 ? code : throw new DomainException("No se pudo generar un código válido para el atributo.");
    }

    private static string? SerializeOptions(CustomFieldDataType dataType, IReadOnlyCollection<string>? options)
    {
        var values = options?.Select(x => x?.Trim() ?? string.Empty).Where(x => x.Length > 0).ToArray() ?? [];
        if (dataType != CustomFieldDataType.Choice)
        {
            if (values.Length > 0) throw new DomainException("Solo los atributos de selección pueden tener opciones.");
            return null;
        }

        if (values.Length is < 2 or > 30 || values.Any(x => x.Length > 80 || x.Any(char.IsControl))
            || values.Distinct(StringComparer.OrdinalIgnoreCase).Count() != values.Length)
            throw new DomainException("Define entre 2 y 30 opciones únicas de hasta 80 caracteres.");
        return JsonSerializer.Serialize(values);
    }
}

public sealed class CustomFieldValue : TenantEntity
{
    private CustomFieldValue() { }

    public CustomFieldValue(Guid tenantId, Guid definitionId, CustomFieldEntityType entityType, Guid recordId,
        string value, Guid updatedByUserId) : base(tenantId)
    {
        if (definitionId == Guid.Empty || recordId == Guid.Empty || updatedByUserId == Guid.Empty || !Enum.IsDefined(entityType))
            throw new DomainException("El registro del atributo no es válido.");
        DefinitionId = definitionId;
        EntityType = entityType;
        RecordId = recordId;
        Value = NormalizeValue(value);
        UpdatedByUserId = updatedByUserId;
        Revision = 1;
    }

    public Guid DefinitionId { get; private set; }
    public CustomFieldEntityType EntityType { get; private set; }
    public Guid RecordId { get; private set; }
    public string Value { get; private set; } = string.Empty;
    public Guid UpdatedByUserId { get; private set; }
    public long Revision { get; private set; }

    public void Change(string value, Guid updatedByUserId, long expectedRevision)
    {
        if (Revision != expectedRevision) throw new ConcurrencyConflictException("El valor del atributo cambió en otra sesión. Recarga antes de guardar.");
        if (updatedByUserId == Guid.Empty) throw new DomainException("Inicia sesión para guardar atributos del registro.");
        Value = NormalizeValue(value);
        UpdatedByUserId = updatedByUserId;
        Revision = checked(Revision + 1);
        MarkUpdated();
    }

    private static string NormalizeValue(string? value)
    {
        var normalized = value?.Trim() ?? string.Empty;
        if (normalized.Length > 2000 || normalized.Any(char.IsControl))
            throw new DomainException("El valor del atributo no puede superar 2,000 caracteres ni incluir caracteres de control.");
        return normalized;
    }
}
