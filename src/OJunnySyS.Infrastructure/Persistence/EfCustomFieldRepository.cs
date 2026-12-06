using Microsoft.EntityFrameworkCore;
using OJunnySyS.Application.Abstractions;
using OJunnySyS.Application.Contracts;
using OJunnySyS.Domain.Common;
using OJunnySyS.Domain.Customers;
using OJunnySyS.Domain.Catalog;
using OJunnySyS.Domain.Features.CustomFields;
using OJunnySyS.Domain.Purchasing;
using OJunnySyS.Domain.Tenancy;

namespace OJunnySyS.Infrastructure.Persistence;

public sealed class EfCustomFieldRepository(IDbContextFactory<StoreDbContext> contextFactory, ITenantContext tenantContext)
    : ICustomFieldRepository
{
    public async Task<IReadOnlyList<CustomFieldDefinition>> GetDefinitionsAsync(CustomFieldEntityType? entityType,
        bool includeInactive, CancellationToken cancellationToken = default)
    {
        await using var db = await CreateDbContextAsync(cancellationToken);
        var query = db.CustomFieldDefinitions.AsNoTracking();
        if (entityType is not null) query = query.Where(x => x.EntityType == entityType.Value);
        if (!includeInactive) query = query.Where(x => x.IsActive);
        return await query.OrderBy(x => x.EntityType).ThenBy(x => x.Name).ToArrayAsync(cancellationToken);
    }

    public async Task<CustomFieldDefinition> CreateDefinitionAsync(CreateCustomFieldDefinitionRequest request,
        CancellationToken cancellationToken = default)
    {
        await using var db = await CreateDbContextAsync(cancellationToken);
        var definition = new CustomFieldDefinition(tenantContext.GetRequiredTenantId(), request.EntityType,
            request.Name, request.DataType, request.IsRequired, request.Options);
        db.CustomFieldDefinitions.Add(definition);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            return definition;
        }
        catch (DbUpdateException ex) when (IsUniqueViolation(ex))
        {
            throw new DomainException("Ya existe un atributo con ese nombre para este tipo de registro.");
        }
    }

    public async Task<CustomFieldDefinition> SetDefinitionActiveAsync(Guid definitionId, bool isActive,
        long expectedRevision, CancellationToken cancellationToken = default)
    {
        await using var db = await CreateDbContextAsync(cancellationToken);
        var definition = await db.CustomFieldDefinitions.SingleOrDefaultAsync(x => x.Id == definitionId, cancellationToken)
            ?? throw new DomainException("El atributo no existe en la empresa activa.");
        definition.SetActive(isActive, expectedRevision);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            return definition;
        }
        catch (DbUpdateConcurrencyException)
        {
            throw new ConcurrencyConflictException("El atributo cambió en otra sesión. Recarga antes de continuar.");
        }
    }

    public async Task<IReadOnlyList<CustomFieldValueDto>> GetValuesAsync(CustomFieldEntityType entityType,
        Guid recordId, CancellationToken cancellationToken = default)
    {
        await using var db = await CreateDbContextAsync(cancellationToken);
        if (!await RecordExistsAsync(db, entityType, recordId, cancellationToken))
            throw new DomainException("El registro no existe en la empresa activa.");

        var definitions = await db.CustomFieldDefinitions.AsNoTracking()
            .Where(x => x.EntityType == entityType && x.IsActive)
            .OrderBy(x => x.Name).ToArrayAsync(cancellationToken);
        if (definitions.Length == 0) return [];

        var ids = definitions.Select(x => x.Id).ToArray();
        var values = await db.CustomFieldValues.AsNoTracking()
            .Where(x => x.EntityType == entityType && x.RecordId == recordId && ids.Contains(x.DefinitionId))
            .ToDictionaryAsync(x => x.DefinitionId, cancellationToken);
        return definitions.Select(x => new CustomFieldValueDto(x.Id, x.Code, x.Name, x.DataType, x.IsRequired,
            x.Options, values.GetValueOrDefault(x.Id)?.Value ?? string.Empty, values.GetValueOrDefault(x.Id)?.Revision)).ToArray();
    }

    public async Task SaveValuesAsync(CustomFieldEntityType entityType, Guid recordId,
        IReadOnlyList<SaveCustomFieldValueRequest> values, CancellationToken cancellationToken = default)
    {
        var (tenantId, userId) = GetActor();
        await using var db = await CreateDbContextAsync(cancellationToken);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        if (!await RecordExistsAsync(db, entityType, recordId, cancellationToken))
            throw new DomainException("El registro no existe en la empresa activa.");

        var ids = values.Select(x => x.DefinitionId).ToArray();
        var activeDefinitions = await db.CustomFieldDefinitions.Where(x => x.EntityType == entityType && x.IsActive)
            .ToDictionaryAsync(x => x.Id, cancellationToken);
        if (!activeDefinitions.Keys.ToHashSet().SetEquals(ids))
            throw new ConcurrencyConflictException("Los atributos disponibles cambiaron. Recarga el registro antes de guardar.");
        foreach (var definition in activeDefinitions.Values)
        {
            var requestedValue = values.Single(x => x.DefinitionId == definition.Id).Value;
            if (definition.IsRequired && string.IsNullOrWhiteSpace(requestedValue))
                throw new DomainException($"Completa el atributo obligatorio «{definition.Name}».");
        }

        var existing = await db.CustomFieldValues.Where(x => x.EntityType == entityType
            && x.RecordId == recordId && ids.Contains(x.DefinitionId)).ToDictionaryAsync(x => x.DefinitionId, cancellationToken);
        foreach (var request in values)
        {
            var current = existing.GetValueOrDefault(request.DefinitionId);
            if (current is null && request.ExpectedRevision is not null)
                throw new ConcurrencyConflictException("El valor del atributo cambió en otra sesión. Recarga antes de guardar.");
            if (current is not null && request.ExpectedRevision != current.Revision)
                throw new ConcurrencyConflictException("El valor del atributo cambió en otra sesión. Recarga antes de guardar.");

            if (string.IsNullOrWhiteSpace(request.Value))
            {
                if (current is not null) db.CustomFieldValues.Remove(current);
                continue;
            }

            if (current is null)
                db.CustomFieldValues.Add(new CustomFieldValue(tenantId, request.DefinitionId, entityType,
                    recordId, request.Value, userId));
            else
                current.Change(request.Value, userId, request.ExpectedRevision!.Value);
        }

        try { await db.SaveChangesAsync(cancellationToken); }
        catch (DbUpdateConcurrencyException)
        {
            throw new ConcurrencyConflictException("Los atributos cambiaron en otra sesión. Recarga antes de guardar.");
        }
        catch (DbUpdateException ex) when (IsUniqueViolation(ex))
        {
            throw new ConcurrencyConflictException("Los atributos cambiaron en otra sesión. Recarga antes de guardar.");
        }
        await transaction.CommitAsync(cancellationToken);
    }

    private (Guid TenantId, Guid UserId) GetActor()
    {
        var tenantId = tenantContext.GetRequiredTenantId();
        var userId = tenantContext.CurrentUserId ?? throw new TenantAccessException("Inicia sesión para guardar atributos personalizados.");
        return (tenantId, userId);
    }

    private async Task<StoreDbContext> CreateDbContextAsync(CancellationToken cancellationToken)
    {
        var db = await contextFactory.CreateDbContextAsync(cancellationToken);
        db.CurrentTenantId = tenantContext.GetRequiredTenantId();
        db.CurrentUserId = tenantContext.CurrentUserId;
        return db;
    }

    private static Task<bool> RecordExistsAsync(StoreDbContext db, CustomFieldEntityType entityType,
        Guid recordId, CancellationToken cancellationToken) => entityType switch
    {
        CustomFieldEntityType.Customer => db.Customers.AnyAsync(x => x.Id == recordId, cancellationToken),
        CustomFieldEntityType.Product => db.Products.AnyAsync(x => x.Id == recordId, cancellationToken),
        CustomFieldEntityType.Supplier => db.Suppliers.AnyAsync(x => x.Id == recordId, cancellationToken),
        _ => Task.FromResult(false)
    };

    private static bool IsUniqueViolation(DbUpdateException exception) =>
        exception.InnerException?.Message.Contains("duplicate", StringComparison.OrdinalIgnoreCase) == true
        || exception.InnerException?.Message.Contains("unique", StringComparison.OrdinalIgnoreCase) == true;
}
