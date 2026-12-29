using System.Text.Json;
using OJunnySyS.Domain.Common;

namespace OJunnySyS.Domain.HumanResources;

public enum CompetencyLevel { Básico, Intermedio, Avanzado }
public sealed record CompetencyRequirement(string Name, CompetencyLevel Level);

public static class RecruitmentProfile
{
    public static (string Objective, string CompetenciesJson) Normalize(string objective, IReadOnlyList<CompetencyRequirement>? competencies)
    {
        var goal = objective.Trim();
        if (goal.Length > 2000) throw new DomainException("El objetivo del puesto admite hasta 2000 caracteres.");
        var requirements = (competencies ?? []).Select(x => new CompetencyRequirement(x.Name.Trim(), x.Level)).ToArray();
        if (requirements.Length > 20 || requirements.Any(x => string.IsNullOrWhiteSpace(x.Name) || x.Name.Length > 120 || !Enum.IsDefined(x.Level))
            || requirements.Select(x => x.Name).Distinct(StringComparer.OrdinalIgnoreCase).Count() != requirements.Length)
            throw new DomainException("Indica hasta veinte competencias distintas, con nombre y nivel válidos.");
        return (goal, JsonSerializer.Serialize(requirements));
    }
    public static IReadOnlyList<CompetencyRequirement> Read(string json) => JsonSerializer.Deserialize<CompetencyRequirement[]>(json) ?? [];
}
