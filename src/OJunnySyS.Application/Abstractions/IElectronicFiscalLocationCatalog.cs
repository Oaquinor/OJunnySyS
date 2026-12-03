using OJunnySyS.Application.Contracts;

namespace OJunnySyS.Application.Abstractions;

public interface IElectronicFiscalLocationCatalog
{
    IReadOnlyList<ElectronicFiscalLocationOption> GetProvinces();
    IReadOnlyList<ElectronicFiscalLocationOption> GetMunicipalities(string provinceCode);
    bool IsValid(string provinceCode, string municipalityCode);
    string GetName(string code);
}
