using System.Globalization;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Options;
using SegurancaSocial.PSi.Client.Configuration;
using SegurancaSocial.PSi.Client.Domain;

namespace SegurancaSocial.PSi.Client.Services;

/// <summary>
/// Cliente REST para consulta de pedidos e upload de comprovativos na PSi.
/// </summary>
public interface IObrigacoesClient
{
    /// <summary>
    /// Consulta os pedidos submetidos pela entidade empregadora, com paginação e filtros opcionais.
    /// </summary>
    /// <param name="filtro">Filtro de consulta.</param>
    /// <param name="ct">Token de cancelamento.</param>
    /// <returns>Página de pedidos ou indicação de erro.</returns>
    Task<PSiResult<PaginatedResult<PedidoResumoDto>>> ConsultarPedidosAsync(
        FiltroPedidosRequest filtro,
        CancellationToken ct = default);

    /// <summary>
    /// Anexa um comprovativo documental a um pedido existente.
    /// </summary>
    /// <param name="request">Dados do comprovativo a enviar.</param>
    /// <param name="ct">Token de cancelamento.</param>
    /// <returns>Identificador do documento criado ou indicação de erro.</returns>
    Task<PSiResult<string>> UploadComprovativoAsync(
        UploadComprovativoRequest request,
        CancellationToken ct = default);
}

/// <summary>
/// Implementação REST de <see cref="IObrigacoesClient"/> sobre o <c>HttpClient</c> nomeado da PSi.
/// </summary>
public sealed class ObrigacoesClient : IObrigacoesClient
{
    private const int TamanhoMaximoPagina = 50;

    private readonly IHttpClientFactory _httpClientFactory;
    private readonly PSiOptions _options;

    /// <summary>
    /// Cria uma nova instância do cliente de obrigações.
    /// </summary>
    /// <param name="httpClientFactory">Fábrica do <c>HttpClient</c> nomeado da PSi.</param>
    /// <param name="options">Opções da PSi.</param>
    public ObrigacoesClient(IHttpClientFactory httpClientFactory, IOptions<PSiOptions> options)
    {
        ArgumentNullException.ThrowIfNull(httpClientFactory);
        ArgumentNullException.ThrowIfNull(options);

        _httpClientFactory = httpClientFactory;
        _options = options.Value;
    }

    /// <inheritdoc />
    public async Task<PSiResult<PaginatedResult<PedidoResumoDto>>> ConsultarPedidosAsync(
        FiltroPedidosRequest filtro,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(filtro);

        if (filtro.DataInicio.HasValue &&
            filtro.DataFim.HasValue &&
            filtro.DataInicio.Value > filtro.DataFim.Value)
        {
            return new PSiResult<PaginatedResult<PedidoResumoDto>>(
                false,
                "VALIDACAO_LOCAL",
                null,
                ["A data de início do filtro não pode ser posterior à data de fim."]);
        }

        var numPagina = Math.Max(1, filtro.NumPagina);
        var tamPagina = Math.Clamp(filtro.TamPagina, 1, TamanhoMaximoPagina);
        var url = ConstruirUrlConsulta(filtro, numPagina, tamPagina);

        using var client = _httpClientFactory.CreateClient(PSiHttpClientNames.Rest);
        using var response = await client.GetAsync(url, ct).ConfigureAwait(false);

        if (!response.IsSuccessStatusCode)
        {
            var erro = await PSiHttpResponse.ReadErrorMessageAsync(response, ct).ConfigureAwait(false);
            return new PSiResult<PaginatedResult<PedidoResumoDto>>(
                false,
                PSiHttpResponse.StatusCode(response),
                null,
                [erro]);
        }

        PaginatedResult<PedidoResumoDto>? dados;
        try
        {
            dados = await response.Content
                .ReadFromJsonAsync<PaginatedResult<PedidoResumoDto>>(ct)
                .ConfigureAwait(false);
        }
        catch (JsonException ex)
        {
            return new PSiResult<PaginatedResult<PedidoResumoDto>>(
                false,
                "RESPOSTA_INVALIDA",
                null,
                [$"Não foi possível ler a resposta da PSi: {ex.Message}"]);
        }

        if (dados is null)
        {
            return new PSiResult<PaginatedResult<PedidoResumoDto>>(
                false,
                "RESPOSTA_INVALIDA",
                null,
                ["A PSi devolveu uma resposta vazia."]);
        }

        return new PSiResult<PaginatedResult<PedidoResumoDto>>(
            true,
            PSiHttpResponse.StatusCode(response),
            dados,
            []);
    }

    /// <inheritdoc />
    public async Task<PSiResult<string>> UploadComprovativoAsync(
        UploadComprovativoRequest request,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (_options.ValidarRegrasLegaisLocalmente)
            PSiLegalValidator.ValidarFicheiroUpload(request);

        using var client = _httpClientFactory.CreateClient(PSiHttpClientNames.Rest);
        var payload = new
        {
            nissEntidadeEmpregadora = _options.NissEntidadeEmpregadora,
            numeroPedido = request.NumeroPedido,
            nomeFicheiro = request.NomeFicheiro,
            ficheiroBase64 = Convert.ToBase64String(request.Conteudo)
        };

        using var response = await client.PostAsJsonAsync("efetuarUploadFicheiro", payload, ct).ConfigureAwait(false);
        if (!response.IsSuccessStatusCode)
        {
            var erro = await PSiHttpResponse.ReadErrorMessageAsync(response, ct).ConfigureAwait(false);
            return new PSiResult<string>(
                false,
                PSiHttpResponse.StatusCode(response),
                null,
                [erro]);
        }

        var idDocumento = await response.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
        return new PSiResult<string>(
            true,
            PSiHttpResponse.StatusCode(response),
            idDocumento,
            []);
    }

    private string ConstruirUrlConsulta(FiltroPedidosRequest filtro, int numPagina, int tamPagina)
    {
        var query = new List<string>
        {
            $"niss-empregador={Uri.EscapeDataString(_options.NissEntidadeEmpregadora)}",
            $"num-pagina={numPagina.ToString(CultureInfo.InvariantCulture)}",
            $"tam-pagina={tamPagina.ToString(CultureInfo.InvariantCulture)}"
        };

        if (!string.IsNullOrWhiteSpace(filtro.EstadoPedido))
            query.Add($"estado={Uri.EscapeDataString(filtro.EstadoPedido.Trim())}");

        if (filtro.DataInicio.HasValue)
            query.Add($"data-inicio={filtro.DataInicio.Value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}");

        if (filtro.DataFim.HasValue)
            query.Add($"data-fim={filtro.DataFim.Value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}");

        return $"ConsultarPedidos?{string.Join("&", query)}";
    }
}
