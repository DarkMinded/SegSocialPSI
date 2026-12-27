using System.Net.Http.Headers;
using System.Text;

namespace SegurancaSocial.PSi.Client.Configuration;

/// <summary>
/// Constrói o cabeçalho de autenticação da PSi, partilhado pelos clientes REST e SOAP.
/// </summary>
internal static class PSiAuthorization
{
    public static AuthenticationHeaderValue CreateHeader(PSiOptions options)
    {
        if (options.UsarBearerToken)
            return new AuthenticationHeaderValue("Bearer", options.PasswordOuToken);

        var credenciais = $"{options.NissEntidadeEmpregadora}:{options.PasswordOuToken}";
        var base64 = Convert.ToBase64String(Encoding.UTF8.GetBytes(credenciais));
        return new AuthenticationHeaderValue("Basic", base64);
    }

    public static string CreateHeaderValue(PSiOptions options) => CreateHeader(options).ToString();
}
