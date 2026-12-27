using System.Net;
using System.Runtime.Serialization;
using System.ServiceModel;
using System.ServiceModel.Channels;
using SegurancaSocial.PSi.Client.Configuration;

namespace SegurancaSocial.PSi.Client.Services;

/// <summary>
/// Namespace e constantes do contrato SOAP de vínculos.
/// </summary>
internal static class PSiVinculoSoap
{
    public const string Namespace = "http://psi.seg-social.pt/vinculos";
}

/// <summary>
/// Fronteira interna que isola o cliente SOAP WCF para permitir testes sem rede.
/// </summary>
internal interface IPSiVinculoSoapGateway
{
    Task<VinculoSoapResponse> RegistarVinculoAsync(
        VinculoSoapPayload request,
        PSiOptions options,
        CancellationToken ct);
}

/// <summary>
/// Implementação WCF do serviço SOAP <c>registarVinculoTrabalhador</c>.
/// </summary>
internal sealed class WcfVinculoSoapGateway : IPSiVinculoSoapGateway
{
    private const int TamanhoMaximoRespostaBytes = 1024 * 1024;

    public async Task<VinculoSoapResponse> RegistarVinculoAsync(
        VinculoSoapPayload request,
        PSiOptions options,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(options);

        var binding = new BasicHttpBinding(BasicHttpSecurityMode.Transport)
        {
            MaxReceivedMessageSize = TamanhoMaximoRespostaBytes
        };

        var endpoint = new EndpointAddress($"{options.BaseUrlSoap}registarVinculoTrabalhador");
        using var soapClient = new PSiVinculoSoapPortClient(binding, endpoint);
        using var scope = new OperationContextScope(soapClient.InnerChannel);

        var authHeader = new HttpRequestMessageProperty();
        authHeader.Headers[HttpRequestHeader.Authorization] = PSiAuthorization.CreateHeaderValue(options);
        OperationContext.Current!.OutgoingMessageProperties[HttpRequestMessageProperty.Name] = authHeader;

        return await soapClient.RegistarVinculoAsync(request).WaitAsync(ct).ConfigureAwait(false);
    }
}

[DataContract(Namespace = PSiVinculoSoap.Namespace)]
internal sealed class VinculoSoapPayload
{
    [DataMember(Order = 0)]
    public string NissEmpregador { get; set; } = "";

    [DataMember(Order = 1)]
    public string NissTrabalhador { get; set; } = "";

    [DataMember(Order = 2)]
    public string DataNascimento { get; set; } = "";

    [DataMember(Order = 3)]
    public string DataInicio { get; set; } = "";

    [DataMember(Order = 4)]
    public int TipoContrato { get; set; }

    [DataMember(Order = 5)]
    public int TipoPrestacao { get; set; }

    [DataMember(Order = 6)]
    public decimal RemuneracaoBase { get; set; }

    [DataMember(Order = 7)]
    public decimal Diuturnidades { get; set; }
}

[DataContract(Namespace = PSiVinculoSoap.Namespace)]
internal sealed class VinculoSoapResponse
{
    [DataMember(Order = 0)]
    public string CodigoRetorno { get; set; } = "";

    [DataMember(Order = 1)]
    public string? NumeroPedidoGerado { get; set; }

    [DataMember(Order = 2)]
    public List<string>? MensagensErro { get; set; }
}

[ServiceContract(Namespace = PSiVinculoSoap.Namespace)]
internal interface IPSiVinculoSoapPort
{
    [OperationContract]
    Task<VinculoSoapResponse> RegistarVinculoAsync(VinculoSoapPayload request);
}

internal sealed class PSiVinculoSoapPortClient(Binding binding, EndpointAddress address)
    : ClientBase<IPSiVinculoSoapPort>(binding, address), IPSiVinculoSoapPort
{
    public Task<VinculoSoapResponse> RegistarVinculoAsync(VinculoSoapPayload request)
        => Channel.RegistarVinculoAsync(request);
}
