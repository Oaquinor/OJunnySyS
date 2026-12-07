namespace OJunnySyS.Infrastructure.Payments;

public sealed class CardNetHostedCheckoutOptions
{
    public bool Enabled { get; set; }
    public CardNetEnvironment Environment { get; set; } = CardNetEnvironment.Certification;
    public string MerchantNumber { get; set; } = string.Empty;
    public string MerchantTerminal { get; set; } = string.Empty;
    public string AcquiringInstitutionCode { get; set; } = "349";
    public string MerchantType { get; set; } = string.Empty;
    public string MerchantName { get; set; } = string.Empty;

    public Uri BaseUri => Environment switch
    {
        CardNetEnvironment.Certification => new Uri("https://labservicios.cardnet.com.do/"),
        CardNetEnvironment.Production => new Uri("https://ecommerce.cardnet.com.do/"),
        _ => throw new InvalidOperationException("El ambiente CardNET no está admitido.")
    };

    public void Validate()
    {
        if (!Enabled) throw new InvalidOperationException("El checkout CardNET no está habilitado.");
        if (!Enum.IsDefined(Environment)) throw new InvalidOperationException("El ambiente CardNET no está admitido.");
        if (string.IsNullOrWhiteSpace(MerchantNumber) || MerchantNumber.Length > 15
            || string.IsNullOrWhiteSpace(MerchantTerminal) || MerchantTerminal.Length > 12
            || string.IsNullOrWhiteSpace(AcquiringInstitutionCode) || AcquiringInstitutionCode.Length != 3
            || string.IsNullOrWhiteSpace(MerchantType) || MerchantType.Length > 4
            || string.IsNullOrWhiteSpace(MerchantName) || MerchantName.Length > 40)
            throw new InvalidOperationException("La configuración de comercio CardNET está incompleta o excede los límites publicados.");
    }
}

public enum CardNetEnvironment { Certification, Production }
