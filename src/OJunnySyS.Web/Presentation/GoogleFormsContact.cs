using System.ComponentModel.DataAnnotations;
using System.Net.Mail;
using OJunnySyS.Application.Abstractions;

namespace OJunnySyS.Web.Presentation;

// Este es el único contenido del CSV que puede cruzar del navegador al circuito.
public sealed class GoogleFormsContact
{
    public string Name { get; init; } = "";
    public string Email { get; init; } = "";

    public string? Check(RecruitmentBoard? board, Guid vacancyId, bool hasDraft)
    {
        if (board is not { CanManage: true } ||
            board.Vacancies.FirstOrDefault(x => x.Id == vacancyId) is not { } vacancy ||
            vacancy.Filled >= vacancy.Slots)
            return "La vacante no está disponible para registrar candidaturas.";
        if (hasDraft)
            return "Hay una candidatura en edición. Conservamos sus datos sin sustituirlos.";
        if (!Plain(Name, 120))
            return "Revisa el nombre. Debe ocupar una línea y tener como máximo 120 caracteres.";
        if (!Plain(Email, 200) || Email.Any(char.IsWhiteSpace) ||
            !new EmailAddressAttribute().IsValid(Email) ||
            !MailAddress.TryCreate(Email, out var parsed) || parsed.Address != Email || !parsed.Host.Contains('.'))
            return "Revisa el correo de contacto. Escribe una sola dirección válida de hasta 200 caracteres.";
        if (board.Candidates.Any(x => x.VacancyId == vacancyId &&
            string.Equals(x.Email, Email, StringComparison.OrdinalIgnoreCase)))
            return "Este correo ya tiene una candidatura en la vacante seleccionada.";
        return null;
    }

    private static bool Plain(string? value, int limit) =>
        !string.IsNullOrWhiteSpace(value) && value.Length <= limit && value.Trim() == value &&
        value[0] is not ('=' or '+' or '-' or '@') &&
        !value.Any(c => char.IsControl(c) || c is >= '\u202a' and <= '\u202e' or >= '\u2066' and <= '\u2069');
}
