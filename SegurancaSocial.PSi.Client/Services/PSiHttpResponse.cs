using System.Globalization;

namespace SegurancaSocial.PSi.Client.Services;

/// <summary>
/// Utilitários partilhados de leitura de respostas HTTP da PSi.
/// </summary>
internal static class PSiHttpResponse
{
    public static async Task<string> ReadErrorMessageAsync(
        HttpResponseMessage response,
        CancellationToken cancellationToken)
    {
        var corpo = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
        if (!string.IsNullOrWhiteSpace(corpo))
            return corpo;

        var motivo = string.IsNullOrWhiteSpace(response.ReasonPhrase)
            ? response.StatusCode.ToString()
            : response.ReasonPhrase;

        return $"HTTP {(int)response.StatusCode} ({motivo})";
    }

    public static string StatusCode(HttpResponseMessage response)
        => ((int)response.StatusCode).ToString(CultureInfo.InvariantCulture);
}
