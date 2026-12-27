namespace SegurancaSocial.PSi.Client.Configuration;

/// <summary>
/// Ambiente da Plataforma de Serviços de Interoperabilidade (PSi) a utilizar.
/// </summary>
public enum PSiAmbiente
{
    /// <summary>Ambiente de Qualidade/testes da Segurança Social.</summary>
    Qualidade,

    /// <summary>Ambiente de Produção da Segurança Social.</summary>
    Producao
}

/// <summary>
/// Configuração do cliente PSi.
/// </summary>
public sealed class PSiOptions
{
    /// <summary>Ambiente PSi a utilizar. Por omissão, <see cref="PSiAmbiente.Qualidade"/>.</summary>
    public PSiAmbiente Ambiente { get; set; } = PSiAmbiente.Qualidade;

    /// <summary>NISS da entidade empregadora (11 dígitos, com dígito de controlo válido).</summary>
    public required string NissEntidadeEmpregadora { get; set; }

    /// <summary>Palavra-passe para autenticação Basic ou token JWT para autenticação Bearer.</summary>
    public required string PasswordOuToken { get; set; }

    /// <summary>Indica se a autenticação usa Bearer token em vez de Basic Auth.</summary>
    public bool UsarBearerToken { get; set; }

    /// <summary>Indica se as regras legais e os limites técnicos são validados localmente antes de chamar a PSi.</summary>
    public bool ValidarRegrasLegalmenteLocalmente { get; set; } = true;

    internal string BaseUrlRest => Ambiente == PSiAmbiente.Producao
        ? "https://app.seg-social.pt/psi/api/"
        : "https://extwww.seg-social.pt/psi/api/";

    internal string BaseUrlSoap => Ambiente == PSiAmbiente.Producao
        ? "https://app.seg-social.pt/psi/ws/"
        : "https://extservices.seg-social.pt/psi/ws/";
}
