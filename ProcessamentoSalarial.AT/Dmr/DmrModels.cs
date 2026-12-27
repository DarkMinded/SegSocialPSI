using System.Xml.Serialization;

namespace ProcessamentoSalarial.AT.Dmr;

/// <summary>
/// Declaração Mensal de Remunerações (DMR-AT) a submeter à Autoridade Tributária.
/// </summary>
[XmlRoot("DeclaracaoMensalRemuneracoes", Namespace = "http://www.portaldasfinancas.gov.pt/dmr")]
public sealed class DmrDeclaracaoXml
{
    /// <summary>Cabecalho da declaração, incluindo os totais globais.</summary>
    [XmlElement("Cabecalho")]
    public required DmrCabecalhoXml Cabecalho { get; set; }

    /// <summary>Beneficiários abrangidos pela declaração.</summary>
    [XmlArray("Beneficiarios")]
    [XmlArrayItem("Beneficiario")]
    public List<DmrBeneficiarioXml> Beneficiarios { get; set; } = [];
}

/// <summary>
/// Cabeçalho e totais globais de uma declaração DMR-AT.
/// </summary>
public sealed class DmrCabecalhoXml
{
    /// <summary>NIF da entidade pagadora.</summary>
    public required string NifEntidadePagadora { get; set; }

    /// <summary>Ano de referência da declaração.</summary>
    public required int Ano { get; set; }

    /// <summary>Mês de referência da declaração (1 a 12).</summary>
    public required int Mes { get; set; }

    /// <summary>1 = primeira declaração do mês; 2 = declaração de substituição.</summary>
    public int TipoDeclaracao { get; set; } = 1;

    /// <summary>Soma de todos os rendimentos declarados.</summary>
    public decimal TotalRendimentos { get; set; }

    /// <summary>Soma de todas as retenções de IRS declaradas.</summary>
    public decimal TotalRetencoesIrs { get; set; }

    /// <summary>Soma de todas as contribuições obrigatórias declaradas.</summary>
    public decimal TotalContribuicoesObrigatorias { get; set; }
}

/// <summary>
/// Beneficiário da DMR-AT e respetivas linhas de rendimento.
/// </summary>
public sealed class DmrBeneficiarioXml
{
    /// <summary>NIF do trabalhador beneficiário.</summary>
    public required string NifTrabalhador { get; set; }

    /// <summary>Linhas de rendimento associadas ao trabalhador.</summary>
    [XmlArray("Rendimentos")]
    [XmlArrayItem("Rendimento")]
    public List<DmrLinhaRendimentoXml> Rendimentos { get; set; } = [];
}

/// <summary>
/// Linha de rendimento de um beneficiário, com o respetivo código oficial da AT.
/// </summary>
public sealed class DmrLinhaRendimentoXml
{
    /// <summary>Código oficial de rendimento, por exemplo <c>A</c>, <c>A21</c> ou <c>A3</c>.</summary>
    public required string CodigoRendimento { get; set; }

    /// <summary>Valor do rendimento, em euros.</summary>
    public required decimal ValorRendimento { get; set; }

    /// <summary>Valor da retenção de IRS, em euros.</summary>
    public decimal ValorRetencaoIrs { get; set; }

    /// <summary>Valor da contribuição para a Segurança Social, em euros.</summary>
    public decimal ValorContribuicaoSegSocial { get; set; }
}
