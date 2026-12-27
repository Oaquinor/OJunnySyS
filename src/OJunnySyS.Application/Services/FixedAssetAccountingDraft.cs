using OJunnySyS.Application.Contracts;
using OJunnySyS.Domain.Accounting;
using OJunnySyS.Domain.Common;

namespace OJunnySyS.Application.Services;

/// <summary>Builds only a management proposal from an explicitly selected period and catalog accounts.</summary>
public static class FixedAssetAccountingDraft
{
    public static FixedAssetAccountingDraftDto Build(FixedAssetDepreciationPreviewDto preview,
        int sequence, Guid expenseAccountId, Guid accumulatedAccountId, IReadOnlyList<ChartAccountDto> accounts)
    {
        if (expenseAccountId == Guid.Empty || accumulatedAccountId == Guid.Empty || expenseAccountId == accumulatedAccountId)
            throw new DomainException("Selecciona dos cuentas distintas del catálogo.");
        var expense = accounts.SingleOrDefault(x => x.Id == expenseAccountId && x.IsActive && x.Type == AccountType.Expense);
        var accumulated = accounts.SingleOrDefault(x => x.Id == accumulatedAccountId && x.IsActive && x.Type == AccountType.Asset);
        if (expense is null || accumulated is null)
            throw new DomainException("La cuenta de gasto o de depreciación acumulada no es válida para esta empresa.");
        var period = preview.Periods.SingleOrDefault(x => x.Sequence == sequence)
            ?? throw new DomainException("Selecciona un período de la estimación.");
        if (period.DepreciationAmount <= 0m)
            throw new DomainException("Este período no tiene depreciación estimada registrable.");
        return new(preview.AssetId, period.PeriodStart, period.Sequence, period.DepreciationAmount,
            expense, accumulated,
            "Propuesta no contabilizada. Confirma la política y que la cuenta de activo seleccionada sea de naturaleza contra-activo; el catálogo actual no diferencia esta naturaleza. No registra ni reserva asientos.");
    }
}

public sealed record FixedAssetAccountingDraftDto(Guid AssetId, DateOnly PeriodStart, int Sequence,
    decimal Amount, ChartAccountDto ExpenseAccount, ChartAccountDto AccumulatedAccount, string Disclaimer);
