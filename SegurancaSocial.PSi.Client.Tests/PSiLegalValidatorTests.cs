using System.ComponentModel.DataAnnotations;
using SegurancaSocial.PSi.Client.Domain;

namespace SegurancaSocial.PSi.Client.Tests;

public class PSiLegalValidatorTests
{
    [Theory]
    [InlineData("12000000000", true)]
    [InlineData("20000000006", true)]
    [InlineData("12009876541", true)]
    [InlineData("23456789012", true)]
    [InlineData("10000000070", true)] // resto 10 => 9 - 10 = -1, convertido em 0
    [InlineData("12000000001", false)] // dígito de controlo errado
    [InlineData("20000000000", false)] // dígito de controlo errado
    [InlineData("32000000006", false)] // primeiro dígito inválido
    [InlineData("02000000006", false)] // primeiro dígito inválido
    [InlineData("1200000000", false)] // comprimento inválido
    [InlineData("120000000000", false)] // comprimento inválido
    [InlineData("1200000000a", false)]
    [InlineData("1٢000000000", false)] // dígito não ASCII
    [InlineData(" 12000000000", false)]
    [InlineData("", false)]
    [InlineData("   ", false)]
    [InlineData(null, false)]
    public void IsNissValido_DeveValidarAlgoritmoCorretamente(string? niss, bool esperado)
    {
        Assert.Equal(esperado, PSiLegalValidator.IsNissValido(niss));
    }

    [Theory]
    [InlineData(-5, ModalidadeContrato.SemTermo, false, null, true)]
    [InlineData(-2, ModalidadeContrato.SemTermo, true, null, true)] // turnos, mas fora das 24h
    [InlineData(-1, ModalidadeContrato.SemTermo, false, null, true)]
    [InlineData(-1, ModalidadeContrato.MuitoCurtaDuracao, false, null, false)]
    [InlineData(-1, ModalidadeContrato.TermoCerto, true, null, false)]
    [InlineData(-1, ModalidadeContrato.MuitoCurtaDuracao, false, "   ", false)]
    [InlineData(-5, ModalidadeContrato.SemTermo, true, "Doença do trabalhador", false)]
    [InlineData(-1, ModalidadeContrato.SemTermo, false, "Motivo justificado", false)]
    [InlineData(0, ModalidadeContrato.SemTermo, false, null, false)]
    [InlineData(10, ModalidadeContrato.SemTermo, false, null, false)]
    public void ValidarVinculo_DeveAplicarRegrasDePrazo(
        int diasRelativosAHoje,
        ModalidadeContrato modalidade,
        bool trabalhoPorTurnos,
        string? justificacao,
        bool deveLancar)
    {
        var hoje = DateOnly.FromDateTime(DateTime.Today);
        var request = CriarVinculo(
            dataInicio: hoje.AddDays(diasRelativosAHoje),
            modalidade: modalidade,
            trabalhoPorTurnos: trabalhoPorTurnos,
            justificacao: justificacao);

        if (deveLancar)
        {
            var ex = Assert.Throws<ValidationException>(() => PSiLegalValidator.ValidarVinculo(request));
            Assert.Contains("fora de prazo legal", ex.Message, StringComparison.OrdinalIgnoreCase);
        }
        else
        {
            Assert.Null(Record.Exception(() => PSiLegalValidator.ValidarVinculo(request)));
        }
    }

    [Fact]
    public void ValidarVinculo_NissInvalido_DeveLancarValidationException()
    {
        var request = CriarVinculo(niss: "12345678901");

        var ex = Assert.Throws<ValidationException>(() => PSiLegalValidator.ValidarVinculo(request));

        Assert.Contains("NISS", ex.Message);
        Assert.Contains("12345678901", ex.Message);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void ValidarVinculo_RemuneracaoNaoPositiva_DeveLancarValidationException(decimal remuneracao)
    {
        var request = CriarVinculo(remuneracao: remuneracao);

        var ex = Assert.Throws<ValidationException>(() => PSiLegalValidator.ValidarVinculo(request));

        Assert.Contains("remuneração base", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void ValidarVinculo_DiuturnidadesNegativas_DeveLancarValidationException()
    {
        var request = CriarVinculo(diuturnidades: -1m);

        var ex = Assert.Throws<ValidationException>(() => PSiLegalValidator.ValidarVinculo(request));

        Assert.Contains("diuturnidades", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void ValidarVinculo_ModalidadeDesconhecida_DeveLancarValidationException()
    {
        var request = CriarVinculo(modalidade: (ModalidadeContrato)99);

        Assert.Throws<ValidationException>(() => PSiLegalValidator.ValidarVinculo(request));
    }

    [Fact]
    public void ValidarVinculo_TipoPrestacaoDesconhecido_DeveLancarValidationException()
    {
        var request = CriarVinculo(tipoPrestacao: (TipoPrestacaoTrabalho)99);

        Assert.Throws<ValidationException>(() => PSiLegalValidator.ValidarVinculo(request));
    }

    [Fact]
    public void ValidarVinculo_DataNascimentoNoFuturo_DeveLancarValidationException()
    {
        var hoje = DateOnly.FromDateTime(DateTime.Today);
        var request = CriarVinculo(
            dataNascimento: hoje.AddDays(1),
            dataInicio: hoje.AddDays(10));

        var ex = Assert.Throws<ValidationException>(() => PSiLegalValidator.ValidarVinculo(request));

        Assert.Contains("nascimento", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void ValidarVinculo_InicioAnteriorOuIgualAoNascimento_DeveLancarValidationException(int diasDepoisDoNascimento)
    {
        var nascimento = new DateOnly(1990, 1, 1);
        var request = CriarVinculo(
            dataNascimento: nascimento,
            dataInicio: nascimento.AddDays(diasDepoisDoNascimento));

        var ex = Assert.Throws<ValidationException>(() => PSiLegalValidator.ValidarVinculo(request));

        Assert.Contains("nascimento", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void ValidarRemuneracaoPermanente_Valida_NaoDeveLancar()
    {
        var request = CriarRemuneracao();

        Assert.Null(Record.Exception(() => PSiLegalValidator.ValidarRemuneracaoPermanente(request)));
    }

    [Fact]
    public void ValidarRemuneracaoPermanente_NissInvalido_DeveLancarValidationException()
    {
        var request = CriarRemuneracao(niss: "12000000001");

        var ex = Assert.Throws<ValidationException>(() => PSiLegalValidator.ValidarRemuneracaoPermanente(request));

        Assert.Equal("NISS do trabalhador inválido.", ex.Message);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-100)]
    public void ValidarRemuneracaoPermanente_BaseNaoPositiva_DeveLancarValidationException(decimal baseMensal)
    {
        var request = CriarRemuneracao(valorBase: baseMensal);

        var ex = Assert.Throws<ValidationException>(() => PSiLegalValidator.ValidarRemuneracaoPermanente(request));

        Assert.Contains("remuneração base", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void ValidarRemuneracaoPermanente_DiuturnidadesNegativas_DeveLancarValidationException()
    {
        var request = CriarRemuneracao(diuturnidades: -0.01m);

        var ex = Assert.Throws<ValidationException>(() => PSiLegalValidator.ValidarRemuneracaoPermanente(request));

        Assert.Contains("diuturnidades", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void ValidarRemuneracaoPermanente_NaturezaVazia_DeveLancarValidationException(string natureza)
    {
        var request = CriarRemuneracao(natureza: natureza);

        var ex = Assert.Throws<ValidationException>(() => PSiLegalValidator.ValidarRemuneracaoPermanente(request));

        Assert.Contains("natureza", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData("contrato.pdf")]
    [InlineData("foto.PNG")]
    [InlineData("digitalizacao.JpG")]
    [InlineData("comprovativo.jpeg")]
    public void ValidarFicheiroUpload_FicheiroValido_NaoDeveLancar(string nomeFicheiro)
    {
        var request = CriarUpload(nomeFicheiro, [1, 2, 3]);

        Assert.Null(Record.Exception(() => PSiLegalValidator.ValidarFicheiroUpload(request)));
    }

    [Fact]
    public void ValidarFicheiroUpload_FicheiroComExatamente3MB_NaoDeveLancar()
    {
        var request = CriarUpload("contrato.pdf", new byte[3 * 1024 * 1024]);

        Assert.Null(Record.Exception(() => PSiLegalValidator.ValidarFicheiroUpload(request)));
    }

    [Fact]
    public void ValidarFicheiroUpload_FicheiroVazio_DeveLancarValidationException()
    {
        var request = CriarUpload("contrato.pdf", []);

        var ex = Assert.Throws<ValidationException>(() => PSiLegalValidator.ValidarFicheiroUpload(request));

        Assert.Contains("vazio", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void ValidarFicheiroUpload_ConteudoNulo_DeveLancarValidationException()
    {
        var request = CriarUpload("contrato.pdf", null!);

        var ex = Assert.Throws<ValidationException>(() => PSiLegalValidator.ValidarFicheiroUpload(request));

        Assert.Contains("vazio", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void ValidarFicheiroUpload_TamanhoSuperior3MB_DeveLancarValidationException()
    {
        var request = CriarUpload("contrato.pdf", new byte[(3 * 1024 * 1024) + 1]);

        var ex = Assert.Throws<ValidationException>(() => PSiLegalValidator.ValidarFicheiroUpload(request));

        Assert.Contains("3 MB", ex.Message);
    }

    [Theory]
    [InlineData("contrato.exe")]
    [InlineData("contrato")]
    [InlineData("contrato.pdf.exe")]
    [InlineData("")]
    public void ValidarFicheiroUpload_ExtensaoNaoPermitida_DeveLancarValidationException(string nomeFicheiro)
    {
        var request = CriarUpload(nomeFicheiro, [1]);

        var ex = Assert.Throws<ValidationException>(() => PSiLegalValidator.ValidarFicheiroUpload(request));

        Assert.Contains("Extensão", ex.Message);
    }

    [Fact]
    public void ValidarFicheiroUpload_NomeCom100Caracteres_NaoDeveLancar()
    {
        var nome = new string('a', 96) + ".pdf";
        Assert.Equal(100, nome.Length);

        var request = CriarUpload(nome, [1]);

        Assert.Null(Record.Exception(() => PSiLegalValidator.ValidarFicheiroUpload(request)));
    }

    [Fact]
    public void ValidarFicheiroUpload_NomeComMaisDe100Caracteres_DeveLancarValidationException()
    {
        var request = CriarUpload(new string('a', 97) + ".pdf", [1]);

        var ex = Assert.Throws<ValidationException>(() => PSiLegalValidator.ValidarFicheiroUpload(request));

        Assert.Contains("100", ex.Message);
    }

    [Theory]
    [InlineData("../contrato.pdf")]
    [InlineData("pasta/contrato.pdf")]
    [InlineData(@"pasta\contrato.pdf")]
    [InlineData("con:trato.pdf")]
    [InlineData("contrato.pdf\n")]
    public void ValidarFicheiroUpload_NomeNaoSanitizado_DeveLancarValidationException(string nomeFicheiro)
    {
        var request = CriarUpload(nomeFicheiro, [1]);

        Assert.Throws<ValidationException>(() => PSiLegalValidator.ValidarFicheiroUpload(request));
    }

    private static RegistoVinculoRequest CriarVinculo(
        DateOnly? dataNascimento = null,
        DateOnly? dataInicio = null,
        string niss = "12009876541",
        ModalidadeContrato modalidade = ModalidadeContrato.SemTermo,
        TipoPrestacaoTrabalho tipoPrestacao = TipoPrestacaoTrabalho.Presencial,
        decimal remuneracao = 1500m,
        decimal diuturnidades = 0m,
        bool trabalhoPorTurnos = false,
        string? justificacao = null)
    {
        var hoje = DateOnly.FromDateTime(DateTime.Today);

        return new RegistoVinculoRequest
        {
            NissTrabalhador = niss,
            DataNascimentoTrabalhador = dataNascimento ?? new DateOnly(1990, 1, 1),
            DataInicioContrato = dataInicio ?? hoje.AddDays(5),
            Modalidade = modalidade,
            TipoPrestacao = tipoPrestacao,
            RemuneracaoBaseMensal = remuneracao,
            Diuturnidades = diuturnidades,
            TrabalhoPorTurnos = trabalhoPorTurnos,
            JustificacaoForaPrazo = justificacao
        };
    }

    private static RemuneracaoPermanenteRequest CriarRemuneracao(
        string niss = "12009876541",
        decimal valorBase = 2000m,
        decimal diuturnidades = 0m,
        string natureza = "P") => new()
    {
        NissTrabalhador = niss,
        DataInicioEfeitos = new DateOnly(2026, 1, 1),
        ValorRemuneracaoBase = valorBase,
        ValorDiuturnidades = diuturnidades,
        CodigoNaturezaRemuneracao = natureza
    };

    private static UploadComprovativoRequest CriarUpload(string nomeFicheiro, byte[] conteudo) => new()
    {
        NumeroPedido = "PED-2026-001",
        NomeFicheiro = nomeFicheiro,
        Conteudo = conteudo
    };
}
