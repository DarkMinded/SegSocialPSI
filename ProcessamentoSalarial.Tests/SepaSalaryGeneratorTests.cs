using System.Globalization;
using System.Xml.Linq;
using ProcessamentoSalarial.Banca.Sepa;

namespace ProcessamentoSalarial.Tests;

public sealed class SepaSalaryGeneratorTests
{
    private static readonly XNamespace Ns = "urn:iso:std:iso:20022:tech:xsd:pain.001.001.03";

    [Fact]
    public void GerarXmlPain001_DeveGerarDocumentoSepaCompleto()
    {
        var lote = CriarLoteExemplo();

        var xml = SepaSalaryGenerator.GerarXmlPain001(lote);

        Assert.StartsWith("<?xml", xml, StringComparison.Ordinal);
        Assert.Contains("\n  <CstmrCdtTrfInitn>", xml.Replace("\r\n", "\n", StringComparison.Ordinal));
        var documento = XDocument.Parse(xml);
        var raiz = documento.Root!;
        Assert.Equal(Ns + "Document", raiz.Name);

        var cstmr = raiz.Element(Ns + "CstmrCdtTrfInitn")!;
        var grpHdr = cstmr.Element(Ns + "GrpHdr")!;
        Assert.Equal("SAL-202612-001", (string?)grpHdr.Element(Ns + "MsgId"));
        Assert.Matches(
            @"^\d{4}-\d{2}-\d{2}T\d{2}:\d{2}:\d{2}Z$",
            (string?)grpHdr.Element(Ns + "CreDtTm"));
        Assert.Equal("2", (string?)grpHdr.Element(Ns + "NbOfTxs"));
        Assert.Equal("3035.20", (string?)grpHdr.Element(Ns + "CtrlSum"));

        var initgPty = grpHdr.Element(Ns + "InitgPty")!;
        Assert.Equal("Tecnologia  Solucoes, Lda.", (string?)initgPty.Element(Ns + "Nm"));
        Assert.Equal(
            "509123456",
            (string?)initgPty.Element(Ns + "Id")!.Element(Ns + "OrgId")!.Element(Ns + "Othr")!.Element(Ns + "Id"));

        var pmtInf = cstmr.Element(Ns + "PmtInf")!;
        Assert.Equal("SAL-202612-001-PMT", (string?)pmtInf.Element(Ns + "PmtInfId"));
        Assert.Equal("TRF", (string?)pmtInf.Element(Ns + "PmtMtd"));
        Assert.Equal("true", (string?)pmtInf.Element(Ns + "BtchBookg"));
        Assert.Equal("2", (string?)pmtInf.Element(Ns + "NbOfTxs"));
        Assert.Equal("3035.20", (string?)pmtInf.Element(Ns + "CtrlSum"));

        var pmtTpInf = pmtInf.Element(Ns + "PmtTpInf")!;
        Assert.Equal("SEPA", (string?)pmtTpInf.Element(Ns + "SvcLvl")!.Element(Ns + "Cd"));
        Assert.Equal("SALA", (string?)pmtTpInf.Element(Ns + "CtgyPurp")!.Element(Ns + "Cd"));

        Assert.Equal("2026-12-23", (string?)pmtInf.Element(Ns + "ReqdExctnDt"));
        Assert.Equal("Tecnologia  Solucoes, Lda.", (string?)pmtInf.Element(Ns + "Dbtr")!.Element(Ns + "Nm"));
        Assert.Equal(
            "PT50000201231234567890154",
            (string?)pmtInf.Element(Ns + "DbtrAcct")!.Element(Ns + "Id")!.Element(Ns + "IBAN"));
        Assert.Equal("EUR", (string?)pmtInf.Element(Ns + "DbtrAcct")!.Element(Ns + "Ccy"));
        Assert.Equal(
            "CGDIPTPL",
            (string?)pmtInf.Element(Ns + "DbtrAgt")!.Element(Ns + "FinInstnId")!.Element(Ns + "BIC"));
        Assert.Equal("SLEV", (string?)pmtInf.Element(Ns + "ChrgBr"));

        var transferencias = pmtInf.Elements(Ns + "CdtTrfTxInf").ToList();
        Assert.Equal(2, transferencias.Count);

        var primeira = transferencias[0];
        Assert.Equal("REC-2026-12-001", (string?)primeira.Element(Ns + "PmtId")!.Element(Ns + "EndToEndId"));
        var montante = primeira.Element(Ns + "Amt")!.Element(Ns + "InstdAmt")!;
        Assert.Equal("EUR", (string?)montante.Attribute("Ccy"));
        Assert.Equal("1951.20", montante.Value);
        Assert.Equal("Joao Miguel Conceicao", (string?)primeira.Element(Ns + "Cdtr")!.Element(Ns + "Nm"));
        Assert.Equal(
            "PT21003506510000000000001",
            (string?)primeira.Element(Ns + "CdtrAcct")!.Element(Ns + "Id")!.Element(Ns + "IBAN"));
        Assert.Equal("Vencimento Dezembro 2026", (string?)primeira.Element(Ns + "RmtInf")!.Element(Ns + "Ustrd"));

        var segunda = transferencias[1];
        Assert.Equal("REC-2026-12-002", (string?)segunda.Element(Ns + "PmtId")!.Element(Ns + "EndToEndId"));
        var montanteSegundo = segunda.Element(Ns + "Amt")!.Element(Ns + "InstdAmt")!;
        Assert.Equal("1084.00", montanteSegundo.Value);
        Assert.Equal("Ana Sofia Magalhaes", (string?)segunda.Element(Ns + "Cdtr")!.Element(Ns + "Nm"));
        Assert.Equal(
            "PT19000700000000000000002",
            (string?)segunda.Element(Ns + "CdtrAcct")!.Element(Ns + "Id")!.Element(Ns + "IBAN"));
    }

    [Fact]
    public void GerarXmlPain001_LoteNaoUnico_DeveDefinirBtchBookgFalse()
    {
        var lote = CriarLoteExemplo() with { LoteUnicoNoExtrato = false };

        var xml = SepaSalaryGenerator.GerarXmlPain001(lote);

        var pmtInf = XDocument.Parse(xml).Root!
            .Element(Ns + "CstmrCdtTrfInitn")!
            .Element(Ns + "PmtInf")!;
        Assert.Equal("false", (string?)pmtInf.Element(Ns + "BtchBookg"));
    }

    [Fact]
    public void GerarXmlPain001_DeveFormatarValoresComPontoDecimalIndependentementeDaCultura()
    {
        var culturaOriginal = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = new CultureInfo("pt-PT");

            var xml = SepaSalaryGenerator.GerarXmlPain001(CriarLoteExemplo());

            Assert.Contains("<CtrlSum>3035.20</CtrlSum>", xml);
            Assert.Contains(">1951.20</InstdAmt>", xml);
            Assert.DoesNotContain("3035,20", xml);
            Assert.DoesNotContain("1951,20", xml);
        }
        finally
        {
            CultureInfo.CurrentCulture = culturaOriginal;
        }
    }

    [Fact]
    public void GerarXmlPain001_LoteNulo_LancaArgumentNullException()
    {
        Assert.Throws<ArgumentNullException>(() => SepaSalaryGenerator.GerarXmlPain001(null!));
    }

    [Fact]
    public void GerarXmlPain001_TransferenciasNulas_LancaArgumentNullException()
    {
        var lote = CriarLoteExemplo() with { Transferencias = null! };

        Assert.Throws<ArgumentNullException>(() => SepaSalaryGenerator.GerarXmlPain001(lote));
    }

    [Fact]
    public void GerarXmlPain001_TransferenciaNula_LancaArgumentException()
    {
        var lote = CriarLoteExemplo() with { Transferencias = [null!] };

        Assert.Throws<ArgumentException>(() => SepaSalaryGenerator.GerarXmlPain001(lote));
    }

    [Fact]
    public void GerarXmlPain001_IbanEmpresaInvalido_LancaArgumentException()
    {
        var lote = CriarLoteExemplo() with { IbanContaEmpresa = "PT50 0035 0651 0000 0000 0000 1" };

        var excecao = Assert.Throws<ArgumentException>(() => SepaSalaryGenerator.GerarXmlPain001(lote));
        Assert.Contains("IBAN da empresa inválido", excecao.Message);
    }

    [Fact]
    public void GerarXmlPain001_IbanTrabalhadorInvalido_LancaArgumentException()
    {
        var trabalhadores = CriarLoteExemplo().Transferencias.ToList();
        trabalhadores[0] = trabalhadores[0] with { IbanTrabalhador = "PT50 0007 0000 0000 0000 0000 2" };
        var lote = CriarLoteExemplo() with { Transferencias = trabalhadores };

        var excecao = Assert.Throws<ArgumentException>(() => SepaSalaryGenerator.GerarXmlPain001(lote));
        Assert.Contains("IBAN inválido para o trabalhador João Miguel Conceição", excecao.Message);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-0.01)]
    public void GerarXmlPain001_ValorLiquidoNaoPositivo_LancaArgumentException(decimal valor)
    {
        var trabalhadores = CriarLoteExemplo().Transferencias.ToList();
        trabalhadores[0] = trabalhadores[0] with { ValorLiquido = valor };
        var lote = CriarLoteExemplo() with { Transferencias = trabalhadores };

        var excecao = Assert.Throws<ArgumentException>(() => SepaSalaryGenerator.GerarXmlPain001(lote));
        Assert.Contains("Valor líquido inválido para João Miguel Conceição", excecao.Message);
    }

    [Fact]
    public void SanitizarTexto_DeveRemoverAcentosECedilhas()
    {
        var limpo = SepaSalaryGenerator.SanitizarTexto("João Conceição & Cª", 50);

        Assert.Equal("Joao Conceicao  C", limpo);
    }

    [Fact]
    public void SanitizarTexto_DevePreservarPontuacaoBasicaEPontuacaoPermitida()
    {
        var limpo = SepaSalaryGenerator.SanitizarTexto("Salário-2026/12 (final), Lda.", 100);

        Assert.Equal("Salario-2026/12 (final), Lda.", limpo);
    }

    [Fact]
    public void SanitizarTexto_DeveTruncarNoTamanhoMaximo()
    {
        Assert.Equal("abcde", SepaSalaryGenerator.SanitizarTexto("abcdefghij", 5));
        Assert.Equal("abcde", SepaSalaryGenerator.SanitizarTexto("abcde", 5));
        Assert.Equal(string.Empty, SepaSalaryGenerator.SanitizarTexto("abc", 0));
    }

    [Fact]
    public void SanitizarTexto_DeveApararEspacosNasExtremidades()
    {
        Assert.Equal("Joao", SepaSalaryGenerator.SanitizarTexto("  João &  ", 50));
    }

    [Fact]
    public void SanitizarTexto_NuloVazioOuEspacos_DevolveStringVazia()
    {
        Assert.Equal(string.Empty, SepaSalaryGenerator.SanitizarTexto(null!, 50));
        Assert.Equal(string.Empty, SepaSalaryGenerator.SanitizarTexto(string.Empty, 50));
        Assert.Equal(string.Empty, SepaSalaryGenerator.SanitizarTexto("   ", 50));
    }

    [Fact]
    public void NormalizarIban_DeveRemoverEspacosEConverterParaMaiusculas()
    {
        Assert.Equal(
            "PT50000201231234567890154",
            SepaSalaryGenerator.NormalizarIban(" pt50 0002 0123 1234 5678 9015 4 "));
    }

    [Fact]
    public void NormalizarIban_Nulo_LancaArgumentNullException()
    {
        Assert.Throws<ArgumentNullException>(() => SepaSalaryGenerator.NormalizarIban(null!));
    }

    [Theory]
    [InlineData("PT50 0002 0123 1234 5678 9015 4")]
    [InlineData("pt50000201231234567890154")]
    [InlineData("DE89370400440532013000")]
    [InlineData("PT21 0035 0651 0000 0000 0000 1")]
    [InlineData("NO2812345678901")]                    // 15 caracteres (limite inferior)
    [InlineData("AB14111111111111111111111111111111")] // 34 caracteres (limite superior)
    public void IsIbanValido_IbanValido_DevolveTrue(string iban)
    {
        Assert.True(SepaSalaryGenerator.IsIbanValido(iban));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("PT50")]
    [InlineData("PT50000201231234567890155")]
    [InlineData("PT50 0002 0123 1234 5678 9015 #")]
    [InlineData("AB251111111111")]                       // 14 caracteres, módulo 97 válido
    [InlineData("AB471111111111111111111111111111111")] // 35 caracteres, módulo 97 válido
    public void IsIbanValido_IbanInvalido_DevolveFalse(string? iban)
    {
        Assert.False(SepaSalaryGenerator.IsIbanValido(iban!));
    }

    [Fact]
    public void IsIbanValido_IbanDemasiadoLongo_DevolveFalse()
    {
        Assert.False(SepaSalaryGenerator.IsIbanValido(new string('A', 35)));
    }

    private static LotePagamentoSalarios CriarLoteExemplo() => new()
    {
        IdMensagem = "SAL-202612-001",
        NomeEmpresaOrdenante = "Tecnologia & Soluções, Lda.",
        NifEmpresaOrdenante = "509123456",
        IbanContaEmpresa = "pt50 0002 0123 1234 5678 9015 4",
        BicBancoEmpresa = " cgdiptpl ",
        DataExecucaoTransferencia = new DateOnly(2026, 12, 23),
        LoteUnicoNoExtrato = true,
        Transferencias =
        [
            new TransferenciaTrabalhador
            {
                ReferenciaPagamento = "REC-2026-12-001",
                NomeTrabalhador = "João Miguel Conceição",
                IbanTrabalhador = "PT21 0035 0651 0000 0000 0000 1",
                ValorLiquido = 1951.20m,
                DescritivoExtrato = "Vencimento Dezembro 2026"
            },
            new TransferenciaTrabalhador
            {
                ReferenciaPagamento = "REC-2026-12-002",
                NomeTrabalhador = "Ana Sofia Magalhães",
                IbanTrabalhador = "PT19 0007 0000 0000 0000 0000 2",
                ValorLiquido = 1084.00m,
                DescritivoExtrato = "Vencimento Dezembro 2026"
            }
        ]
    };
}
