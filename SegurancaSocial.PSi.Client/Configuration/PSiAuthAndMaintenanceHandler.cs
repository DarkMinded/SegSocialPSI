using Microsoft.Extensions.Options;

namespace SegurancaSocial.PSi.Client.Configuration;

/// <summary>
/// Injeta a autenticação PSi em cada pedido REST e traduz falhas de rede ocorridas
/// durante a janela de manutenção do ambiente de Qualidade (12h00–16h00 em Lisboa).
/// </summary>
internal sealed class PSiAuthAndMaintenanceHandler : DelegatingHandler
{
    private static readonly TimeZoneInfo LisbonTimeZone =
        TimeZoneInfo.FindSystemTimeZoneById("Europe/Lisbon");

    private readonly PSiOptions _options;
    private readonly TimeProvider _timeProvider;

    public PSiAuthAndMaintenanceHandler(IOptions<PSiOptions> options, TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(timeProvider);

        _options = options.Value;
        _timeProvider = timeProvider;
    }

    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        request.Headers.Authorization = PSiAuthorization.CreateHeader(_options);

        try
        {
            return await base.SendAsync(request, cancellationToken).ConfigureAwait(false);
        }
        catch (HttpRequestException ex) when (IsJanelaManutencaoQualidade())
        {
            throw new InvalidOperationException(
                "Falha na comunicação com o ambiente de Qualidade da PSi. " +
                "Nota: O ambiente de testes da Segurança Social está indisponível diariamente entre as 12h00 e as 16h00.",
                ex);
        }
    }

    internal bool IsJanelaManutencaoQualidade()
    {
        if (_options.Ambiente != PSiAmbiente.Qualidade)
            return false;

        var horaDeLisboa = TimeZoneInfo.ConvertTime(_timeProvider.GetUtcNow(), LisbonTimeZone);
        return horaDeLisboa.Hour is >= 12 and < 16;
    }
}
