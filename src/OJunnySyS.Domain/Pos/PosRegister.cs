using System.Text.RegularExpressions;
using OJunnySyS.Domain.Common;
using OJunnySyS.Domain.Inventory;

namespace OJunnySyS.Domain.Pos;

/// <summary>A tenant-owned POS register. Its immutable code is shared with cash shifts and historical sales.</summary>
public sealed class PosRegister : TenantEntity
{
    private PosRegister() { }
    private readonly List<PosRegisterUser> _authorizedUsers = [];
    private readonly List<PosRegisterPaymentDestination> _paymentDestinations = [];

    public PosRegister(Guid tenantId, string code, string name, Guid warehouseId, Guid? defaultSellerUserId = null, Guid? defaultPriceListId = null, Guid? defaultCostCenterId = null, Guid? defaultPaymentMethodId = null) : base(tenantId)
    {
        if (warehouseId == Guid.Empty) throw new DomainException("El almacén del terminal es obligatorio.");
        Code = NormalizeCode(code);
        Name = NormalizeName(name);
        WarehouseId = warehouseId;
        SaleNumberPrefix = $"V-{Code}-";
        ReturnNumberPrefix = $"NC-{Code}-";
        CashReceiptNumberPrefix = $"RC-{Code}-";
        CashExpenseNumberPrefix = $"G-{Code}-";
        if (defaultSellerUserId == Guid.Empty) throw new DomainException("El vendedor predeterminado no es válido.");
        DefaultSellerUserId = defaultSellerUserId;
        if (defaultPriceListId == Guid.Empty) throw new DomainException("La lista de precios predeterminada no es válida.");
        DefaultPriceListId = defaultPriceListId;
        if (defaultCostCenterId == Guid.Empty) throw new DomainException("El centro de costo predeterminado no es válido.");
        DefaultCostCenterId = defaultCostCenterId;
        if (defaultPaymentMethodId == Guid.Empty) throw new DomainException("El medio de pago predeterminado no es válido.");
        DefaultPaymentMethodId = defaultPaymentMethodId;
        IsActive = true;
    }

    public string Code { get; private set; } = "";
    public string Name { get; private set; } = "";
    public Guid WarehouseId { get; private set; }
    public string SaleNumberPrefix { get; private set; } = "V-MAIN-";
    public long SaleNextNumber { get; private set; } = 1;
    public string ReturnNumberPrefix { get; private set; } = "NC-MAIN-";
    public long ReturnNextNumber { get; private set; } = 1;
    public string CashReceiptNumberPrefix { get; private set; } = "RC-MAIN-";
    public long CashReceiptNextNumber { get; private set; } = 1;
    public string CashExpenseNumberPrefix { get; private set; } = "G-MAIN-";
    public long CashExpenseNextNumber { get; private set; } = 1;
    public int NumberWidth { get; private set; } = 6;
    public Guid? DefaultSellerUserId { get; private set; }
    public Guid? DefaultPriceListId { get; private set; }
    public Guid? DefaultCostCenterId { get; private set; }
    public Guid? DefaultPaymentMethodId { get; private set; }
    public string? ReceiptLegalName { get; private set; }
    public string? ReceiptTaxIdentifier { get; private set; }
    public string? ReceiptBusinessPhone { get; private set; }
    public string? ReceiptBusinessAddress { get; private set; }
    public string? ReceiptHeader { get; private set; }
    public string? ReceiptFooter { get; private set; }
    public PosReceiptLayout? ReceiptLayout { get; private set; }
    public IReadOnlyCollection<PosRegisterUser> AuthorizedUsers => _authorizedUsers;
    public IReadOnlyCollection<PosRegisterPaymentDestination> PaymentDestinations => _paymentDestinations;
    public bool IsActive { get; private set; }
    public long Revision { get; private set; }

    public void Rename(string name, long expectedRevision)
    {
        EnsureRevision(expectedRevision);
        Name = NormalizeName(name);
        AdvanceRevision();
    }

    public void ChangeWarehouse(Guid warehouseId, long expectedRevision)
    {
        EnsureRevision(expectedRevision);
        if (warehouseId == Guid.Empty) throw new DomainException("El almacén del terminal es obligatorio.");
        if (WarehouseId == warehouseId) return;
        WarehouseId = warehouseId;
        AdvanceRevision();
    }

    public void SetDefaultSeller(Guid? sellerUserId, long expectedRevision)
    {
        EnsureRevision(expectedRevision);
        if (sellerUserId == Guid.Empty) throw new DomainException("El vendedor predeterminado no es válido.");
        if (DefaultSellerUserId == sellerUserId) return;
        DefaultSellerUserId = sellerUserId;
        AdvanceRevision();
    }

    public void SetDefaultPriceList(Guid? priceListId, long expectedRevision)
    {
        EnsureRevision(expectedRevision);
        if (priceListId == Guid.Empty) throw new DomainException("La lista de precios predeterminada no es válida.");
        if (DefaultPriceListId == priceListId) return;
        DefaultPriceListId = priceListId;
        AdvanceRevision();
    }

    public void SetDefaultCostCenter(Guid? costCenterId, long expectedRevision)
    {
        EnsureRevision(expectedRevision);
        if (costCenterId == Guid.Empty) throw new DomainException("El centro de costo predeterminado no es válido.");
        if (DefaultCostCenterId == costCenterId) return;
        DefaultCostCenterId = costCenterId;
        AdvanceRevision();
    }

    public void SetDefaultPaymentMethod(Guid? paymentMethodId, long expectedRevision)
    {
        EnsureRevision(expectedRevision);
        if (paymentMethodId == Guid.Empty) throw new DomainException("El medio de pago predeterminado no es válido.");
        if (DefaultPaymentMethodId == paymentMethodId) return;
        DefaultPaymentMethodId = paymentMethodId;
        AdvanceRevision();
    }

    public void SetReceiptDetails(string? legalName, string? taxIdentifier, string? businessPhone, string? businessAddress,
        string? header, string? footer, long expectedRevision)
    {
        EnsureRevision(expectedRevision);
        var normalized = (OptionalText(legalName, 120, "nombre legal"), OptionalText(taxIdentifier, 50, "identificación fiscal"),
            OptionalText(businessPhone, 40, "teléfono"), OptionalText(businessAddress, 240, "dirección"),
            OptionalText(header, 500, "encabezado"), OptionalText(footer, 500, "pie"));
        if (normalized == (ReceiptLegalName, ReceiptTaxIdentifier, ReceiptBusinessPhone, ReceiptBusinessAddress, ReceiptHeader, ReceiptFooter)) return;
        (ReceiptLegalName, ReceiptTaxIdentifier, ReceiptBusinessPhone, ReceiptBusinessAddress, ReceiptHeader, ReceiptFooter) = normalized;
        AdvanceRevision();
    }

    public void SetReceiptLayout(PosReceiptLayout? layout, long expectedRevision)
    {
        EnsureRevision(expectedRevision);
        if (Equals(ReceiptLayout, layout)) return;
        ReceiptLayout = layout;
        AdvanceRevision();
    }

    private static string? OptionalText(string? value, int maxLength, string label)
    {
        var normalized = string.IsNullOrWhiteSpace(value) ? null : value.Trim();
        if (normalized?.Length > maxLength) throw new DomainException($"El {label} del comprobante no puede superar {maxLength} caracteres.");
        return normalized;
    }

    public void ConfigureDocumentNumbering(string salePrefix, string returnPrefix, string cashReceiptPrefix,
        string cashExpensePrefix, int numberWidth, long expectedRevision)
    {
        EnsureRevision(expectedRevision);
        if (numberWidth is < 1 or > 12) throw new DomainException("La longitud de las secuencias debe estar entre 1 y 12 dígitos.");
        var sales = NormalizePrefix(salePrefix, "ventas");
        var returns = NormalizePrefix(returnPrefix, "devoluciones");
        var receipts = NormalizePrefix(cashReceiptPrefix, "recibos de caja");
        var expenses = NormalizePrefix(cashExpensePrefix, "gastos de caja");
        if (receipts == expenses) throw new DomainException("Los recibos y gastos de caja requieren prefijos diferentes.");
        if ((sales, returns, receipts, expenses, numberWidth) == (SaleNumberPrefix, ReturnNumberPrefix, CashReceiptNumberPrefix, CashExpenseNumberPrefix, NumberWidth)) return;
        SaleNumberPrefix = sales;
        ReturnNumberPrefix = returns;
        CashReceiptNumberPrefix = receipts;
        CashExpenseNumberPrefix = expenses;
        NumberWidth = numberWidth;
        AdvanceRevision();
    }

    public string NextSaleNumber() { EnsureSequence(SaleNextNumber); var number = SaleNextNumber; SaleNextNumber = checked(number + 1); return FormatNext(SaleNumberPrefix, number); }
    public string NextReturnNumber() { EnsureSequence(ReturnNextNumber); var number = ReturnNextNumber; ReturnNextNumber = checked(number + 1); return FormatNext(ReturnNumberPrefix, number); }
    public string NextCashReceiptNumber() { EnsureSequence(CashReceiptNextNumber); var number = CashReceiptNextNumber; CashReceiptNextNumber = checked(number + 1); return FormatNext(CashReceiptNumberPrefix, number); }
    public string NextCashExpenseNumber() { EnsureSequence(CashExpenseNextNumber); var number = CashExpenseNextNumber; CashExpenseNextNumber = checked(number + 1); return FormatNext(CashExpenseNumberPrefix, number); }

    private string FormatNext(string prefix, long number) => prefix + number.ToString("D" + NumberWidth, System.Globalization.CultureInfo.InvariantCulture);
    private static void EnsureSequence(long nextNumber)
    {
        if (nextNumber < 1 || nextNumber == long.MaxValue) throw new DomainException("La secuencia documental alcanzó su límite; contacta a soporte antes de continuar facturando.");
    }

    public void SetAuthorizedUsers(IEnumerable<Guid>? userIds, long expectedRevision)
    {
        EnsureRevision(expectedRevision);
        var ids = userIds?.ToArray() ?? [];
        if (ids.Any(x => x == Guid.Empty) || ids.Distinct().Count() != ids.Length)
            throw new DomainException("La asignación de usuarios contiene identificadores inválidos o repetidos.");
        var current = _authorizedUsers.Select(x => x.UserId).Order().ToArray();
        var requested = ids.Distinct().Order().ToArray();
        if (current.SequenceEqual(requested)) return;
        _authorizedUsers.Clear();
        foreach (var userId in requested) _authorizedUsers.Add(new PosRegisterUser(TenantId, Id, userId));
        AdvanceRevision();
    }

    public void SetPaymentDestinations(IEnumerable<(Guid PaymentMethodId, Guid BankAccountId)>? destinations, long expectedRevision)
    {
        EnsureRevision(expectedRevision);
        var requested = destinations?.ToArray() ?? [];
        if (requested.Length > 200 || requested.Any(x => x.PaymentMethodId == Guid.Empty || x.BankAccountId == Guid.Empty) ||
            requested.Select(x => x.PaymentMethodId).Distinct().Count() != requested.Length)
            throw new DomainException("Los destinos bancarios deben tener medios distintos y cuentas válidas.");
        var current = _paymentDestinations.Select(x => (x.PaymentMethodId, x.BankAccountId)).OrderBy(x => x.PaymentMethodId).ToArray();
        var normalized = requested.OrderBy(x => x.PaymentMethodId).ToArray();
        if (current.SequenceEqual(normalized)) return;
        _paymentDestinations.Clear();
        foreach (var (methodId, bankId) in normalized)
            _paymentDestinations.Add(new PosRegisterPaymentDestination(TenantId, Id, methodId, bankId));
        AdvanceRevision();
    }

    public void SetActive(bool active, long expectedRevision)
    {
        EnsureRevision(expectedRevision);
        if (IsActive == active) return;
        IsActive = active;
        AdvanceRevision();
    }

    public static string NormalizeCode(string? code)
    {
        var normalized = code?.Trim().ToUpperInvariant() ?? "";
        if (normalized.Length is < 1 or > 40 || !Regex.IsMatch(normalized, "^[A-Z0-9][A-Z0-9_-]*$"))
            throw new DomainException("El código de terminal debe tener hasta 40 caracteres: letras, números, guiones o guiones bajos.");
        return normalized;
    }

    private static string NormalizeName(string? name)
    {
        var normalized = name?.Trim() ?? "";
        if (normalized.Length is < 2 or > 120) throw new DomainException("El nombre del terminal debe tener entre 2 y 120 caracteres.");
        return normalized;
    }

    private static string NormalizePrefix(string? prefix, string label)
    {
        var value = prefix?.Trim().ToUpperInvariant() ?? "";
        if (value.Length is < 1 or > 48 || !Regex.IsMatch(value, "^[A-Z0-9][A-Z0-9_-]*$"))
            throw new DomainException($"El prefijo de {label} debe contener de 1 a 48 letras, números, guiones o guiones bajos.");
        return value;
    }

    private void EnsureRevision(long expectedRevision)
    {
        if (Revision != expectedRevision) throw new ConcurrencyConflictException("El terminal cambió en otra sesión. Recarga la página antes de guardar.");
    }

    private void AdvanceRevision()
    {
        Revision = checked(Revision + 1);
        MarkUpdated();
    }
}
