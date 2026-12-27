using System.Globalization;
using System.Text;
using System.Xml;
using System.Xml.Linq;

namespace ProcessamentoSalarial.AT.Dmr;

/// <summary>
/// Gera o ficheiro XML da Declaração Mensal de Remunerações (DMR-AT).
/// </summary>
public static class DmrAtGenerator
{
    private static readonly XNamespace Namespace = "http://www.portaldasfinancas.gov.pt/dmr";

    /// <summary>
    /// Calcula os totais globais da declaração e serializa-a para XML no formato da AT.
    /// </summary>
    /// <param name="declaracao">Declaração DMR-AT a serializar.</param>
    /// <returns>Documento XML em UTF-8 sem BOM.</returns>
    /// <exception cref="ArgumentNullException">Lançada quando a declaração, o cabeçalho ou a lista de beneficiários é nula.</exception>
    /// <exception cref="ArgumentException">Lançada quando a declaração contém beneficiários ou linhas de rendimento nulos.</exception>
    public static string GerarXml(DmrDeclaracaoXml declaracao)
    {
        ArgumentNullException.ThrowIfNull(declaracao);

        var cabecalho = declaracao.Cabecalho
            ?? throw new ArgumentNullException(nameof(declaracao), "O cabeçalho da declaração é obrigatório.");
        var beneficiarios = declaracao.Beneficiarios
            ?? throw new ArgumentNullException(nameof(declaracao), "A lista de beneficiários é obrigatória.");

        decimal totalRendimentos = 0m;
        decimal totalRetencoesIrs = 0m;
        decimal totalContribuicoes = 0m;
        var beneficiariosXml = new List<XElement>(beneficiarios.Count);

        foreach (var beneficiario in beneficiarios)
        {
            if (beneficiario is null)
                throw new ArgumentException("A declaração contém um beneficiário nulo.", nameof(declaracao));

            var rendimentos = beneficiario.Rendimentos
                ?? throw new ArgumentException("A lista de rendimentos de um beneficiário é obrigatória.", nameof(declaracao));
            var rendimentosXml = new List<XElement>(rendimentos.Count);

            foreach (var linha in rendimentos)
            {
                if (linha is null)
                    throw new ArgumentException("A declaração contém uma linha de rendimento nula.", nameof(declaracao));

                totalRendimentos += linha.ValorRendimento;
                totalRetencoesIrs += linha.ValorRetencaoIrs;
                totalContribuicoes += linha.ValorContribuicaoSegSocial;

                rendimentosXml.Add(new XElement(Namespace + "Rendimento",
                    new XElement(Namespace + "CodigoRendimento", linha.CodigoRendimento),
                    new XElement(Namespace + "ValorRendimento", FormatarValor(linha.ValorRendimento)),
                    new XElement(Namespace + "ValorRetencaoIrs", FormatarValor(linha.ValorRetencaoIrs)),
                    new XElement(Namespace + "ValorContribuicaoSegSocial", FormatarValor(linha.ValorContribuicaoSegSocial))));
            }

            beneficiariosXml.Add(new XElement(Namespace + "Beneficiario",
                new XElement(Namespace + "NifTrabalhador", beneficiario.NifTrabalhador),
                new XElement(Namespace + "Rendimentos", rendimentosXml)));
        }

        cabecalho.TotalRendimentos = totalRendimentos;
        cabecalho.TotalRetencoesIrs = totalRetencoesIrs;
        cabecalho.TotalContribuicoesObrigatorias = totalContribuicoes;

        var documento = new XDocument(
            new XDeclaration("1.0", "utf-8", null),
            new XElement(Namespace + "DeclaracaoMensalRemuneracoes",
                new XElement(Namespace + "Cabecalho",
                    new XElement(Namespace + "NifEntidadePagadora", cabecalho.NifEntidadePagadora),
                    new XElement(Namespace + "Ano", cabecalho.Ano.ToString(CultureInfo.InvariantCulture)),
                    new XElement(Namespace + "Mes", cabecalho.Mes.ToString(CultureInfo.InvariantCulture)),
                    new XElement(Namespace + "TipoDeclaracao", cabecalho.TipoDeclaracao.ToString(CultureInfo.InvariantCulture)),
                    new XElement(Namespace + "TotalRendimentos", FormatarValor(cabecalho.TotalRendimentos)),
                    new XElement(Namespace + "TotalRetencoesIrs", FormatarValor(cabecalho.TotalRetencoesIrs)),
                    new XElement(Namespace + "TotalContribuicoesObrigatorias", FormatarValor(cabecalho.TotalContribuicoesObrigatorias))),
                new XElement(Namespace + "Beneficiarios", beneficiariosXml)));

        return Serializar(documento);
    }

    private static string FormatarValor(decimal valor)
        => valor.ToString("F2", CultureInfo.InvariantCulture);

    private static string Serializar(XDocument documento)
    {
        using var stream = new MemoryStream();
        var settings = new XmlWriterSettings
        {
            Encoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false),
            Indent = true
        };

        using (var writer = XmlWriter.Create(stream, settings))
            documento.Save(writer);

        return Encoding.UTF8.GetString(stream.ToArray());
    }
}
