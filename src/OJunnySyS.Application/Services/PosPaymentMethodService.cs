using OJunnySyS.Application.Abstractions;
using OJunnySyS.Application.Contracts;
using OJunnySyS.Domain.Common;

namespace OJunnySyS.Application.Services;

public sealed class PosPaymentMethodService(IPosPaymentMethodRepository repository, IPaymentQrCodeRenderer qrCodeRenderer)
{
    public Task<IReadOnlyList<TenantPaymentMethodDto>> GetAsync(bool includeInactive = false, CancellationToken ct = default) =>
        repository.GetAsync(includeInactive, ct);
    public async Task<string> GetQrCodeSvgAsync(Guid id, CancellationToken ct = default)
    {
        if (id == Guid.Empty) throw new DomainException("El medio de pago no existe en esta empresa.");
        var payload = await repository.GetQrPayloadAsync(id, ct);
        if (string.IsNullOrWhiteSpace(payload))
            throw new DomainException("El medio de pago no tiene un código QR activo.");
        return qrCodeRenderer.RenderSvg(payload);
    }
    public Task<TenantPaymentMethodDto> CreateAsync(CreatePaymentMethodRequest request, CancellationToken ct = default) => repository.CreateAsync(request, ct);
    public Task<TenantPaymentMethodDto> UpdateAsync(Guid id, UpdatePaymentMethodRequest request, CancellationToken ct = default) => repository.UpdateAsync(id, request, ct);
    public Task<TenantPaymentMethodDto> SetActiveAsync(Guid id, SetPaymentMethodActiveRequest request, CancellationToken ct = default) => repository.SetActiveAsync(id, request, ct);
}
