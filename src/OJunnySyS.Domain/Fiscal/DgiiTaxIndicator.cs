namespace OJunnySyS.Domain.Fiscal;

/// <summary>DGII's line-level billing indicator used by the electronic fiscal document format.</summary>
public enum DgiiTaxIndicator
{
    NotBillable = 0,
    Itbis18Percent = 1,
    Itbis16Percent = 2,
    ItbisZeroRated = 3,
    Exempt = 4
}
