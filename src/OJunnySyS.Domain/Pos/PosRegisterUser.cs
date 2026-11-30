using OJunnySyS.Domain.Common;

namespace OJunnySyS.Domain.Pos;

/// <summary>Restricts a POS register to selected tenant users. An empty assignment list means every active tenant user.</summary>
public sealed class PosRegisterUser : TenantEntity
{
    private PosRegisterUser() { }

    internal PosRegisterUser(Guid tenantId, Guid registerId, Guid userId) : base(tenantId)
    {
        if (registerId == Guid.Empty || userId == Guid.Empty)
            throw new DomainException("El terminal y el usuario asignado son obligatorios.");
        RegisterId = registerId;
        UserId = userId;
    }

    public Guid RegisterId { get; private set; }
    public Guid UserId { get; private set; }
}
