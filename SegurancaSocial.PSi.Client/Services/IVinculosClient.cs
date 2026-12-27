using System.Globalization;
using Microsoft.Extensions.Options;
using SegurancaSocial.PSi.Client.Configuration;
using SegurancaSocial.PSi.Client.Domain;

namespace SegurancaSocial.PSi.Client.Services;

/// <summary>
/// Cliente para registo de vínculos de trabalhadores através do serviço SOAP da PSi.
/// </summary>
public interface IVinculosClient
{
    /// <summary>
    /// Comunica à PSi a admissão de um trabalhador.
    /// </summary>
    /// <param name="request">Dados do vínculo a registar.</param>
    /// <param name="ct">Token de cancelamento.</param>
    /// <returns>Resultado do registo, incluindo o número de pedido gerado.</returns>
    Task<PSiResult<string>> RegistarVinculoAsync(
        RegistoVinculoRequest request,
        CancellationToken ct = default);
}

/// <summary>
/// Implementação de <see cref="IVinculosClient"/> que encapsula o contrato SOAP da PSi.
/// </summary>
public sealed class VinculosClient : IVinculosClient
{
    private readonly PSiOptions _options;
    private readonly IPSiVinculoSoapGateway _gateway;

    /// <summary>
    /// Cria uma nova instância do cliente de vínculos.
    /// </summary>
    /// <param name="options">Opções da PSi.</param>
    public VinculosClient(IOptions<PSiOptions> options)
        : this(options, new WcfVinculoSoapGateway())
    {
    }

    internal VinculosClient(IOptions<PSiOptions> options, IPSiVinculoSoapGateway gateway)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(gateway);

        _options = options.Value;
        _gateway = gateway;
    }

    /// <inheritdoc />
    public async Task<PSiResult<string>> RegistarVinculoAsync(
        RegistoVinculoRequest request,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (_options.ValidarRegrasLegalmenteLocalmente)
            PSiLegalValidator.ValidarVinculo(request);

        var soapRequest = MapToSoapPayload(request);
        var soapResponse = await _gateway
            .RegistarVinculoAsync(soapRequest, _options, ct)
            .ConfigureAwait(false);

        var sucesso = soapResponse.CodigoRetorno is "0" or "1";

        return new PSiResult<string>(
            Sucesso: sucesso,
            CodigoRetorno: soapResponse.CodigoRetorno,
            Dados: soapResponse.NumeroPedidoGerado,
            MensagensErro: soapResponse.MensagensErro ?? []);
    }

    private VinculoSoapPayload MapToSoapPayload(RegistoVinculoRequest req) => new()
    {
        NissEmpregador = _options.NissEntidadeEmpregadora,
        NissTrabalhador = req.NissTrabalhador,
        DataNascimento = req.DataNascimentoTrabalhador.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
        DataInicio = req.DataInicioContrato.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
        TipoContrato = (int)req.Modalidade,
        TipoPrestacao = (int)req.TipoPrestacao,
        RemuneracaoBase = req.RemuneracaoBaseMensal,
        Diuturnidades = req.Diuturnidades
    };
}
