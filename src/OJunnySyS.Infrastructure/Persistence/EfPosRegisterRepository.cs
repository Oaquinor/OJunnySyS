using Microsoft.EntityFrameworkCore;
using OJunnySyS.Application.Abstractions;
using OJunnySyS.Application.Contracts;
using OJunnySyS.Domain.Common;
using OJunnySyS.Domain.Cash;
using OJunnySyS.Domain.Accounting;
using OJunnySyS.Domain.Pos;
using OJunnySyS.Domain.Sales;
using OJunnySyS.Infrastructure.Identity;

namespace OJunnySyS.Infrastructure.Persistence;

public sealed class EfPosRegisterRepository(
    IDbContextFactory<StoreDbContext> contextFactory,
    ITenantContext tenantContext,
    ITenantAccessGuard tenantAccess) : IPosRegisterRepository
{
    public async Task<IReadOnlyList<PosRegister>> GetRegistersAsync(bool includeInactive, CancellationToken cancellationToken = default)
    {
        await using var db = await CreateDbContextAsync(cancellationToken);
        IQueryable<PosRegister> registers = db.PosRegisters.AsNoTracking().Include(x => x.AuthorizedUsers).Include(x => x.PaymentDestinations);
        if (!includeInactive) registers = registers.Where(x => x.IsActive);
        return await registers.AsSplitQuery().OrderBy(x => x.Name).ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<PosRegister>> GetAccessibleRegistersAsync(CancellationToken cancellationToken = default)
    {
        var userId = tenantContext.CurrentUserId ?? throw new DomainException("Inicia sesión para consultar los terminales POS disponibles.");
        await using var db = await CreateDbContextAsync(cancellationToken);
        return await db.PosRegisters.AsNoTracking().AsSplitQuery().Include(x => x.AuthorizedUsers).Include(x => x.PaymentDestinations)
            .Where(x => x.IsActive && (!db.PosRegisterUsers.Any(a => a.RegisterId == x.Id) ||
                                      db.PosRegisterUsers.Any(a => a.RegisterId == x.Id && a.UserId == userId)))
            .OrderBy(x => x.Name).ToListAsync(cancellationToken);
    }

    public async Task<PosRegister> CreateRegisterAsync(string code, string name, Guid warehouseId, Guid? defaultSellerUserId = null, IReadOnlyCollection<Guid>? allowedUserIds = null, Guid? defaultPriceListId = null, IReadOnlyCollection<PosRegisterPaymentDestinationDto>? paymentDestinations = null, string? saleNumberPrefix = null, string? returnNumberPrefix = null, string? cashReceiptNumberPrefix = null, string? cashExpenseNumberPrefix = null, int? numberWidth = null, Guid? defaultCostCenterId = null, string? receiptLegalName = null, string? receiptTaxIdentifier = null, string? receiptBusinessPhone = null, string? receiptBusinessAddress = null, string? receiptHeader = null, string? receiptFooter = null, PosReceiptLayoutDto? receiptLayout = null, CancellationToken cancellationToken = default, Guid? defaultPaymentMethodId = null)
    {
        var tenantId = tenantContext.GetRequiredTenantId();
        await using var db = await CreateDbContextAsync(cancellationToken);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        _ = await db.Tenants.FromSqlInterpolated($"SELECT * FROM Tenants WHERE Id = {tenantId} FOR UPDATE").SingleOrDefaultAsync(cancellationToken)
            ?? throw new DomainException("La empresa activa no existe.");
        if (!await db.Warehouses.AnyAsync(x => x.Id == warehouseId && x.IsActive, cancellationToken))
            throw new DomainException("Selecciona un almacén activo de esta empresa.");
        await ValidateDefaultSellerAsync(db, tenantId, defaultSellerUserId, cancellationToken);
        await ValidateAllowedUsersAsync(db, tenantId, allowedUserIds, cancellationToken);
        await ValidateDefaultPriceListAsync(db, defaultPriceListId, cancellationToken);
        await ValidateDefaultCostCenterAsync(db, defaultCostCenterId, cancellationToken);
        await ValidateDefaultPaymentMethodAsync(db, defaultPaymentMethodId, cancellationToken);
        await ValidatePaymentDestinationsAsync(db, tenantId, paymentDestinations, cancellationToken);
        var register = new PosRegister(tenantId, code, name, warehouseId, defaultSellerUserId, defaultPriceListId, defaultCostCenterId, defaultPaymentMethodId);
        register.SetReceiptDetails(receiptLegalName, receiptTaxIdentifier, receiptBusinessPhone, receiptBusinessAddress, receiptHeader, receiptFooter, register.Revision);
        register.SetReceiptLayout(MapReceiptLayout(receiptLayout), register.Revision);
        if (saleNumberPrefix is not null || returnNumberPrefix is not null || cashReceiptNumberPrefix is not null || cashExpenseNumberPrefix is not null || numberWidth is not null)
            register.ConfigureDocumentNumbering(saleNumberPrefix ?? register.SaleNumberPrefix, returnNumberPrefix ?? register.ReturnNumberPrefix,
                cashReceiptNumberPrefix ?? register.CashReceiptNumberPrefix, cashExpenseNumberPrefix ?? register.CashExpenseNumberPrefix,
                numberWidth ?? register.NumberWidth, register.Revision);
        await ValidateNumberingPrefixesAsync(db, register, cancellationToken);
        register.SetAuthorizedUsers(allowedUserIds, register.Revision);
        register.SetPaymentDestinations(paymentDestinations?.Select(x => (x.PaymentMethodId, x.BankAccountId)), register.Revision);
        if (defaultSellerUserId is { } sellerId && allowedUserIds is { Count: > 0 } && !allowedUserIds.Contains(sellerId))
            throw new DomainException("El vendedor predeterminado debe estar habilitado en este terminal.");
        if (await db.PosRegisters.AnyAsync(x => x.Code == register.Code || x.Name == register.Name, cancellationToken))
            throw new DomainException("Ya existe un terminal con ese código o nombre.");
        db.PosRegisters.Add(register);
        try { await db.SaveChangesAsync(cancellationToken); }
        catch (DbUpdateException) { throw new DomainException("Ya existe un terminal con ese código o nombre."); }
        await transaction.CommitAsync(cancellationToken);
        return register;
    }

    public async Task<PosRegister> UpdateRegisterAsync(Guid id, string name, Guid warehouseId, long expectedRevision, Guid? defaultSellerUserId = null, IReadOnlyCollection<Guid>? allowedUserIds = null, Guid? defaultPriceListId = null, IReadOnlyCollection<PosRegisterPaymentDestinationDto>? paymentDestinations = null, string? saleNumberPrefix = null, string? returnNumberPrefix = null, string? cashReceiptNumberPrefix = null, string? cashExpenseNumberPrefix = null, int? numberWidth = null, Guid? defaultCostCenterId = null, string? receiptLegalName = null, string? receiptTaxIdentifier = null, string? receiptBusinessPhone = null, string? receiptBusinessAddress = null, string? receiptHeader = null, string? receiptFooter = null, bool updateReceiptDetails = false, PosReceiptLayoutDto? receiptLayout = null, bool updateReceiptLayout = false, CancellationToken cancellationToken = default, Guid? defaultPaymentMethodId = null)
    {
        var tenantId = tenantContext.GetRequiredTenantId();
        await using var db = await CreateDbContextAsync(cancellationToken);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        _ = await db.Tenants.FromSqlInterpolated($"SELECT * FROM Tenants WHERE Id = {tenantId} FOR UPDATE").SingleOrDefaultAsync(cancellationToken)
            ?? throw new DomainException("La empresa activa no existe.");
        var register = await db.PosRegisters.FromSqlInterpolated($"SELECT * FROM PosRegisters WHERE Id = {id} AND TenantId = {tenantId} FOR UPDATE").Include(x => x.AuthorizedUsers).Include(x => x.PaymentDestinations).SingleOrDefaultAsync(cancellationToken)
            ?? throw new DomainException("El terminal no existe en esta empresa.");
        if (register.Revision != expectedRevision)
            throw new ConcurrencyConflictException("El terminal cambió en otra sesión. Recarga la página antes de guardar.");
        await ValidateDefaultSellerAsync(db, tenantId, defaultSellerUserId, cancellationToken);
        await ValidateAllowedUsersAsync(db, tenantId, allowedUserIds, cancellationToken);
        await ValidateDefaultPriceListAsync(db, defaultPriceListId, cancellationToken);
        await ValidateDefaultCostCenterAsync(db, defaultCostCenterId, cancellationToken);
        await ValidateDefaultPaymentMethodAsync(db, defaultPaymentMethodId, cancellationToken);
        await ValidatePaymentDestinationsAsync(db, tenantId, paymentDestinations, cancellationToken);
        if (defaultSellerUserId is { } sellerId && allowedUserIds is { Count: > 0 } && !allowedUserIds.Contains(sellerId))
            throw new DomainException("El vendedor predeterminado debe estar habilitado en este terminal.");
        if (!await db.Warehouses.AnyAsync(x => x.Id == warehouseId && x.IsActive, cancellationToken))
            throw new DomainException("Selecciona un almacén activo de esta empresa.");
        if (warehouseId != register.WarehouseId && await db.CashSessions.AnyAsync(x => x.RegisterCode == register.Code && x.Status == CashSessionStatus.Open, cancellationToken))
            throw new DomainException("Cierra el turno de esta terminal antes de cambiar su almacén.");
        register.Rename(name, expectedRevision);
        register.ChangeWarehouse(warehouseId, register.Revision);
        register.SetDefaultSeller(defaultSellerUserId, register.Revision);
        register.SetAuthorizedUsers(allowedUserIds, register.Revision);
        register.SetDefaultPriceList(defaultPriceListId, register.Revision);
        register.SetDefaultCostCenter(defaultCostCenterId, register.Revision);
        register.SetDefaultPaymentMethod(defaultPaymentMethodId, register.Revision);
        if (updateReceiptDetails)
            register.SetReceiptDetails(receiptLegalName, receiptTaxIdentifier, receiptBusinessPhone, receiptBusinessAddress, receiptHeader, receiptFooter, register.Revision);
        if (updateReceiptLayout)
            register.SetReceiptLayout(MapReceiptLayout(receiptLayout), register.Revision);
        register.SetPaymentDestinations(paymentDestinations?.Select(x => (x.PaymentMethodId, x.BankAccountId)), register.Revision);
        if (saleNumberPrefix is not null || returnNumberPrefix is not null || cashReceiptNumberPrefix is not null || cashExpenseNumberPrefix is not null || numberWidth is not null)
            register.ConfigureDocumentNumbering(saleNumberPrefix ?? register.SaleNumberPrefix, returnNumberPrefix ?? register.ReturnNumberPrefix,
                cashReceiptNumberPrefix ?? register.CashReceiptNumberPrefix, cashExpenseNumberPrefix ?? register.CashExpenseNumberPrefix,
                numberWidth ?? register.NumberWidth, register.Revision);
        await ValidateNumberingPrefixesAsync(db, register, cancellationToken);
        if (await db.PosRegisters.AnyAsync(x => x.Id != id && x.Name == register.Name, cancellationToken))
            throw new DomainException("Ya existe un terminal con ese nombre.");
        try { await db.SaveChangesAsync(cancellationToken); }
        catch (DbUpdateConcurrencyException) { throw new ConcurrencyConflictException("El terminal cambió en otra sesión. Recarga la página antes de guardar."); }
        catch (DbUpdateException) { throw new DomainException("Ya existe un terminal con ese nombre."); }
        await transaction.CommitAsync(cancellationToken);
        return register;
    }

    public async Task<PosRegister> SetRegisterActiveAsync(Guid id, bool isActive, long expectedRevision, CancellationToken cancellationToken = default)
    {
        var tenantId = tenantContext.GetRequiredTenantId();
        await using var db = await CreateDbContextAsync(cancellationToken);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        _ = await db.Tenants.FromSqlInterpolated($"SELECT * FROM Tenants WHERE Id = {tenantId} FOR UPDATE").SingleOrDefaultAsync(cancellationToken)
            ?? throw new DomainException("La empresa activa no existe.");
        var register = await db.PosRegisters.FromSqlInterpolated($"SELECT * FROM PosRegisters WHERE Id = {id} AND TenantId = {tenantId} FOR UPDATE").Include(x => x.AuthorizedUsers).Include(x => x.PaymentDestinations).SingleOrDefaultAsync(cancellationToken)
            ?? throw new DomainException("El terminal no existe en esta empresa.");
        if (register.Revision != expectedRevision)
            throw new ConcurrencyConflictException("El terminal cambió en otra sesión. Recarga la página antes de guardar.");
        if (!isActive)
        {
            if (await db.CashSessions.AnyAsync(x => x.RegisterCode == register.Code && x.Status == CashSessionStatus.Open, cancellationToken))
                throw new DomainException("Cierra primero el turno abierto de este terminal.");
            if (await db.PosRegisters.CountAsync(x => x.IsActive, cancellationToken) <= 1)
                throw new DomainException("Debe quedar al menos un terminal POS activo.");
        }
        register.SetActive(isActive, expectedRevision);
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return register;
    }

    private async Task<StoreDbContext> CreateDbContextAsync(CancellationToken cancellationToken)
    {
        var tenantId = tenantContext.GetRequiredTenantId();
        await tenantAccess.EnsureCanOperateAsync(tenantId, tenantContext.CurrentUserId, cancellationToken);
        var db = await contextFactory.CreateDbContextAsync(cancellationToken);
        db.CurrentTenantId = tenantId;
        db.CurrentUserId = tenantContext.CurrentUserId;
        return db;
    }

    private static async Task ValidateDefaultSellerAsync(StoreDbContext db, Guid tenantId, Guid? sellerUserId, CancellationToken cancellationToken)
    {
        if (sellerUserId is null) return;
        _ = await PosSellerAuthorization.RequireActiveSellerNameAsync(db, tenantId, sellerUserId, cancellationToken);
    }

    private static async Task ValidateAllowedUsersAsync(StoreDbContext db, Guid tenantId, IReadOnlyCollection<Guid>? userIds, CancellationToken cancellationToken)
    {
        if (userIds is null or { Count: 0 }) return;
        if (userIds.Count > 500 || userIds.Any(x => x == Guid.Empty) || userIds.Distinct().Count() != userIds.Count)
            throw new DomainException("La lista de usuarios permitidos no es válida.");
        var tenantUsers = await db.Users.CountAsync(x => x.TenantId == tenantId && userIds.Contains(x.Id), cancellationToken);
        if (tenantUsers != userIds.Count) throw new DomainException("Todos los usuarios asignados deben pertenecer a esta empresa.");
    }

    private static async Task ValidateDefaultPriceListAsync(StoreDbContext db, Guid? priceListId, CancellationToken cancellationToken)
    {
        if (priceListId is null) return;
        if (!await db.PriceLists.AnyAsync(x => x.Id == priceListId && x.IsActive, cancellationToken))
            throw new DomainException("La lista de precios predeterminada debe estar activa en esta empresa.");
    }

    private static async Task ValidateDefaultCostCenterAsync(StoreDbContext db, Guid? costCenterId, CancellationToken cancellationToken)
    {
        if (costCenterId is null) return;
        if (!await db.CostCenters.AnyAsync(x => x.Id == costCenterId && x.IsActive, cancellationToken))
            throw new DomainException("El centro de costo predeterminado debe estar activo en esta empresa.");
    }

    private static async Task ValidateDefaultPaymentMethodAsync(StoreDbContext db, Guid? paymentMethodId, CancellationToken cancellationToken)
    {
        if (paymentMethodId is null) return;
        if (!await db.TenantPaymentMethods.AnyAsync(x => x.Id == paymentMethodId && x.IsActive, cancellationToken))
            throw new DomainException("El medio de pago predeterminado debe estar activo en esta empresa.");
    }

    private static PosReceiptLayout? MapReceiptLayout(PosReceiptLayoutDto? layout) => layout is null ? null : new PosReceiptLayout(
        layout.PaperWidthMm, layout.Design, layout.CompactLineSpacing, layout.FontFamily, layout.FontSize,
        layout.MarginLeftMm, layout.MarginRightMm, layout.ShowCustomer, layout.ShowSku, layout.ShowTax,
        layout.ShowUnitPrice, layout.ShowLineTotals);

    private static async Task ValidatePaymentDestinationsAsync(StoreDbContext db, Guid tenantId,
        IReadOnlyCollection<PosRegisterPaymentDestinationDto>? destinations, CancellationToken ct)
    {
        if (destinations is null or { Count: 0 }) return;
        if (destinations.Count > 200 || destinations.Select(x => x.PaymentMethodId).Distinct().Count() != destinations.Count ||
            destinations.Any(x => x.PaymentMethodId == Guid.Empty || x.BankAccountId == Guid.Empty))
            throw new DomainException("Los destinos bancarios deben tener medios distintos y cuentas válidas.");
        var methodIds = destinations.Select(x => x.PaymentMethodId).ToArray();
        var methods = await db.TenantPaymentMethods.Where(x => x.IsActive && methodIds.Contains(x.Id)).ToListAsync(ct);
        if (methods.Count != methodIds.Length || methods.Any(x => x.Type == PaymentMethodType.Cash))
            throw new DomainException("Asigna cuentas bancarias solo a medios activos de tarjeta, transferencia u otros.");
        var bankIds = destinations.Select(x => x.BankAccountId).Distinct().ToArray();
        var banks = await db.BankAccounts.Where(x => x.IsActive && bankIds.Contains(x.Id)).ToListAsync(ct);
        var currency = await db.Tenants.Where(x => x.Id == tenantId).Select(x => x.CurrencyCode).SingleAsync(ct);
        if (banks.Count != bankIds.Length || banks.Any(x => !string.Equals(x.CurrencyCode, currency, StringComparison.OrdinalIgnoreCase)))
            throw new DomainException("Selecciona cuentas bancarias activas en la moneda contable de la empresa.");
        var ledgerIds = banks.Select(x => x.LedgerAccountId).Distinct().ToArray();
        var validLedgerIds = await db.ChartAccounts.Where(x => x.IsActive && x.Type == AccountType.Asset && x.Code.StartsWith("10") && ledgerIds.Contains(x.Id))
            .Select(x => x.Id).ToListAsync(ct);
        if (validLedgerIds.Count != ledgerIds.Length) throw new DomainException("Cada cuenta bancaria debe vincularse a una cuenta contable activa de efectivo o banco.");
    }

    private static async Task ValidateNumberingPrefixesAsync(StoreDbContext db, PosRegister register, CancellationToken ct)
    {
        var otherRegisters = await db.PosRegisters.AsNoTracking().Where(x => x.Id != register.Id)
            .Select(x => new { x.SaleNumberPrefix, x.ReturnNumberPrefix, x.CashReceiptNumberPrefix, x.CashExpenseNumberPrefix }).ToListAsync(ct);
        var cashPrefixes = otherRegisters.SelectMany(x => new[] { x.CashReceiptNumberPrefix, x.CashExpenseNumberPrefix })
            .Append(register.CashReceiptNumberPrefix).Append(register.CashExpenseNumberPrefix).ToArray();
        var documentPrefixes = otherRegisters.SelectMany(x => new[] { x.SaleNumberPrefix, x.ReturnNumberPrefix })
            .Append(register.SaleNumberPrefix).Append(register.ReturnNumberPrefix).ToArray();
        if (cashPrefixes.Distinct(StringComparer.OrdinalIgnoreCase).Count() != cashPrefixes.Length ||
            documentPrefixes.Distinct(StringComparer.OrdinalIgnoreCase).Count() != documentPrefixes.Length)
            throw new DomainException("Los prefijos de ventas/devoluciones y de recibos/gastos deben ser únicos entre terminales.");
    }
}
