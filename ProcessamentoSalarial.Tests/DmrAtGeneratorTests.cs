using System.Globalization;
using System.Xml.Linq;
using ProcessamentoSalarial.AT.Dmr;

namespace ProcessamentoSalarial.Tests;

public sealed class DmrAtGeneratorTests
{
    private static readonly XNamespace Ns = "http://www.portaldasfinancas.gov.pt/dmr";

    [Fact]
    public void GerarXml_DeveCalcularTotaisGlobaisCorretamente()
    {
        var dmr = CriarDeclaracaoExemplo();

        var xml = DmrAtGenerator.GerarXml(dmr);

        Assert.Equal(4111.20m, dmr.Cabecalho.TotalRendimentos);
        Assert.Equal(647m, dmr.Cabecalho.TotalRetencoesIrs);
        Assert.Equal(429m, dmr.Cabecalho.TotalContribuicoesObrigatorias);
        Assert.Contains("<TotalRendimentos>4111.20</TotalRendimentos>", xml);
        Assert.Contains("<TotalRetencoesIrs>647.00</TotalRetencoesIrs>", xml);
        Assert.Contains("<TotalContribuicoesObrigatorias>429.00</TotalContribuicoesObrigatorias>", xml);
    }

    [Fact]
    public void GerarXml_DeveUsarNamespaceEEstruturaOficiais()
    {
        var dmr = CriarDeclaracaoExemplo();

        var xml = DmrAtGenerator.GerarXml(dmr);
        var documento = XDocument.Parse(xml);
        var raiz = documento.Root!;

        Assert.StartsWith("<?xml", xml, StringComparison.Ordinal);
        Assert.Contains("\n  <Cabecalho>", xml.Replace("\r\n", "\n", StringComparison.Ordinal));
        Assert.Equal(Ns + "DeclaracaoMensalRemuneracoes", raiz.Name);

        var cabecalho = raiz.Element(Ns + "Cabecalho")!;
        Assert.Equal("509123456", (string?)cabecalho.Element(Ns + "NifEntidadePagadora"));
        Assert.Equal("2026", (string?)cabecalho.Element(Ns + "Ano"));
        Assert.Equal("12", (string?)cabecalho.Element(Ns + "Mes"));
        Assert.Equal("1", (string?)cabecalho.Element(Ns + "TipoDeclaracao"));

        var beneficiarios = raiz.Element(Ns + "Beneficiarios")!
            .Elements(Ns + "Beneficiario")
            .ToList();
        Assert.Equal(2, beneficiarios.Count);

        var rendimentos = beneficiarios[0].Element(Ns + "Rendimentos")!
            .Elements(Ns + "Rendimento")
            .ToList();
        Assert.Equal(2, rendimentos.Count);
        Assert.Equal("210987654", (string?)beneficiarios[0].Element(Ns + "NifTrabalhador"));
        Assert.Equal("A", (string?)rendimentos[0].Element(Ns + "CodigoRendimento"));
        Assert.Equal("2500.00", (string?)rendimentos[0].Element(Ns + "ValorRendimento"));
        Assert.Equal("485.00", (string?)rendimentos[0].Element(Ns + "ValorRetencaoIrs"));
        Assert.Equal("275.00", (string?)rendimentos[0].Element(Ns + "ValorContribuicaoSegSocial"));
        Assert.Equal("A21", (string?)rendimentos[1].Element(Ns + "CodigoRendimento"));
        Assert.Equal("211.20", (string?)rendimentos[1].Element(Ns + "ValorRendimento"));
        Assert.Equal("0.00", (string?)rendimentos[1].Element(Ns + "ValorRetencaoIrs"));
        Assert.Equal("0.00", (string?)rendimentos[1].Element(Ns + "ValorContribuicaoSegSocial"));
    }

    [Fact]
    public void GerarXml_DeveFormatarValoresComPontoDecimalIndependentementeDaCultura()
    {
        var culturaOriginal = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = new CultureInfo("pt-PT");
            var dmr = CriarDeclaracaoExemplo();

            var xml = DmrAtGenerator.GerarXml(dmr);

            Assert.Contains("<TotalRendimentos>4111.20</TotalRendimentos>", xml);
            Assert.DoesNotContain("4111,20", xml);
        }
        finally
        {
            CultureInfo.CurrentCulture = culturaOriginal;
        }
    }

    [Fact]
    public void GerarXml_SemBeneficiarios_DeveGerarTotaisZerados()
    {
        var dmr = new DmrDeclaracaoXml
        {
            Cabecalho = new DmrCabecalhoXml
            {
                NifEntidadePagadora = "509123456",
                Ano = 2026,
                Mes = 1
            }
        };

        var xml = DmrAtGenerator.GerarXml(dmr);
        var documento = XDocument.Parse(xml);

        Assert.Equal(0m, dmr.Cabecalho.TotalRendimentos);
        Assert.Equal(0m, dmr.Cabecalho.TotalRetencoesIrs);
        Assert.Equal(0m, dmr.Cabecalho.TotalContribuicoesObrigatorias);
        Assert.Empty(documento.Root!.Element(Ns + "Beneficiarios")!.Elements(Ns + "Beneficiario"));
        Assert.Contains("<TotalRendimentos>0.00</TotalRendimentos>", xml);
    }

    [Fact]
    public void GerarXml_DeclaracaoNula_LancaArgumentNullException()
    {
        Assert.Throws<ArgumentNullException>(() => DmrAtGenerator.GerarXml(null!));
    }

    [Fact]
    public void GerarXml_CabecalhoNulo_LancaArgumentNullException()
    {
        var dmr = new DmrDeclaracaoXml { Cabecalho = null! };

        Assert.Throws<ArgumentNullException>(() => DmrAtGenerator.GerarXml(dmr));
    }

    [Fact]
    public void GerarXml_BeneficiariosNulo_LancaArgumentNullException()
    {
        var dmr = CriarDeclaracaoExemplo();
        dmr.Beneficiarios = null!;

        Assert.Throws<ArgumentNullException>(() => DmrAtGenerator.GerarXml(dmr));
    }

    [Fact]
    public void GerarXml_BeneficiarioNulo_LancaArgumentException()
    {
        var dmr = CriarDeclaracaoExemplo();
        dmr.Beneficiarios.Add(null!);

        Assert.Throws<ArgumentException>(() => DmrAtGenerator.GerarXml(dmr));
    }

    [Fact]
    public void GerarXml_RendimentosNulo_LancaArgumentException()
    {
        var dmr = CriarDeclaracaoExemplo();
        dmr.Beneficiarios[0].Rendimentos = null!;

        Assert.Throws<ArgumentException>(() => DmrAtGenerator.GerarXml(dmr));
    }

    [Fact]
    public void GerarXml_RendimentoNulo_LancaArgumentException()
    {
        var dmr = CriarDeclaracaoExemplo();
        dmr.Beneficiarios[0].Rendimentos.Add(null!);

        Assert.Throws<ArgumentException>(() => DmrAtGenerator.GerarXml(dmr));
    }

    private static DmrDeclaracaoXml CriarDeclaracaoExemplo() => new()
    {
        Cabecalho = new DmrCabecalhoXml
        {
            NifEntidadePagadora = "509123456",
            Ano = 2026,
            Mes = 12,
            TipoDeclaracao = 1
        },
        Beneficiarios =
        [
            new DmrBeneficiarioXml
            {
                NifTrabalhador = "210987654",
                Rendimentos =
                [
                    new DmrLinhaRendimentoXml
                    {
                        CodigoRendimento = "A",
                        ValorRendimento = 2500.00m,
                        ValorRetencaoIrs = 485.00m,
                        ValorContribuicaoSegSocial = 275.00m
                    },
                    new DmrLinhaRendimentoXml
                    {
                        CodigoRendimento = "A21",
                        ValorRendimento = 211.20m,
                        ValorRetencaoIrs = 0m,
                        ValorContribuicaoSegSocial = 0m
                    }
                ]
            },
            new DmrBeneficiarioXml
            {
                NifTrabalhador = "245678901",
                Rendimentos =
                [
                    new DmrLinhaRendimentoXml
                    {
                        CodigoRendimento = "A",
                        ValorRendimento = 1400.00m,
                        ValorRetencaoIrs = 162.00m,
                        ValorContribuicaoSegSocial = 154.00m
                    }
                ]
            }
        ]
    };
}
