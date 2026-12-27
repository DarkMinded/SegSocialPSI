using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.Net.Http.Json;
using Microsoft.Extensions.Options;
using SegurancaSocial.PSi.Client.Configuration;
using SegurancaSocial.PSi.Client.Domain;

namespace SegurancaSocial.PSi.Client.Services;

/// <summary>
/// Cliente REST para comunicação de remunerações à PSi.
/// </summary>
public interface IRemuneracoesClient
{
    /// <summary>
    /// Comunica uma remuneração permanente de um trabalhador à entidade empregadora.
    /// </summary>
    /// <param name="request">Dados da remuneração a comunicar.</param>
    /// <param name="ct">Token de cancelamento.</param>
    /// <returns>Resultado da comunicação.</returns>
    Task<PSiResult<bool>> ComunicarRemuneracaoPermanenteAsync(
        RemuneracaoPermanenteRequest request,
        CancellationToken ct = default);
}

/// <summary>
/// Implementação REST de <see cref="IRemuneracoesClient"/> sobre o <c>HttpClient</c> nomeado da PSi.
/// </summary>
public sealed class RemuneracoesClient : IRemuneracoesClient
{
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly PSiOptions _options;

    /// <summary>
    /// Cria uma nova instância do cliente de remunerações.
    /// </summary>
    /// <param name="httpClientFactory">Fábrica do <c>HttpClient</c> nomeado da PSi.</param>
    /// <param name="options">Opções da PSi.</param>
    public RemuneracoesClient(IHttpClientFactory httpClientFactory, IOptions<PSiOptions> options)
    {
        ArgumentNullException.ThrowIfNull(httpClientFactory);
        ArgumentNullException.ThrowIfNull(options);

        _httpClientFactory = httpClientFactory;
        _options = options.Value;
    }

    /// <inheritdoc />
    public async Task<PSiResult<bool>> ComunicarRemuneracaoPermanenteAsync(
        RemuneracaoPermanenteRequest request,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (_options.ValidarRegrasLegalmenteLocalmente)
        {
            try
            {
                PSiLegalValidator.ValidarRemuneracaoPermanente(request);
            }
            catch (ValidationException ex)
            {
                return new PSiResult<bool>(false, "VALIDACAO_LOCAL", false, [ex.Message]);
            }
        }

        using var client = _httpClientFactory.CreateClient(PSiHttpClientNames.Rest);
        var payload = new
        {
            nissEntidadeEmpregadora = _options.NissEntidadeEmpregadora,
            nissTrabalhador = request.NissTrabalhador,
            dataInicioEfeitos = request.DataInicioEfeitos.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            valorRemuneracaoBase = request.ValorRemuneracaoBase,
            valorDiuturnidades = request.ValorDiuturnidades,
            natureza = request.CodigoNaturezaRemuneracao
        };

        using var response = await client.PostAsJsonAsync(
            "comunicarRemuneracoesPermanentesTrabalhadorEntidadeEmpregadora",
            payload,
            ct).ConfigureAwait(false);

        // A PSi devolve 204 No Content quando a comunicação é aceite sem corpo de resposta.
        if (response.StatusCode == System.Net.HttpStatusCode.NoContent || response.IsSuccessStatusCode)
        {
            return new PSiResult<bool>(
                true,
                PSiHttpResponse.StatusCode(response),
                true,
                []);
        }

        var erroDetalhe = await PSiHttpResponse.ReadErrorMessageAsync(response, ct).ConfigureAwait(false);
        return new PSiResult<bool>(
            false,
            PSiHttpResponse.StatusCode(response),
            false,
            [erroDetalhe]);
    }
}
