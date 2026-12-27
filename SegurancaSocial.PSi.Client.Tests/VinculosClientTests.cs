using System.ComponentModel.DataAnnotations;
using System.Runtime.Serialization;
using System.Text;
using SegurancaSocial.PSi.Client.Domain;
using SegurancaSocial.PSi.Client.Services;

namespace SegurancaSocial.PSi.Client.Tests;

public class VinculosClientTests
{
    [Theory]
    [InlineData("0", true)]
    [InlineData("1", true)]
    [InlineData("2", false)]
    [InlineData("", false)]
    public async Task RegistarVinculo_MapeiaCodigoDeRetornoEMensagens(string codigo, bool sucesso)
    {
        var gateway = new FakeSoapGateway
        {
            Handler = (_, _, _) => Task.FromResult(new VinculoSoapResponse
            {
                CodigoRetorno = codigo,
                NumeroPedidoGerado = "PED-7",
                MensagensErro = sucesso ? null : ["Erro devolvido pela PSi."]
            })
        };
        var client = new VinculosClient(TestOptions.Options(), gateway);

        var result = await client.RegistarVinculoAsync(CriarVinculo());

        Assert.Equal(sucesso, result.Sucesso);
        Assert.Equal(codigo, result.CodigoRetorno);
        Assert.Equal("PED-7", result.Dados);
        if (sucesso)
        {
            Assert.Empty(result.MensagensErro);
        }
        else
        {
            Assert.Equal("Erro devolvido pela PSi.", Assert.Single(result.MensagensErro));
        }
    }

    [Fact]
    public async Task RegistarVinculo_MapeiaPedidoParaPayloadSoapEEncaminhaContexto()
    {
        var hoje = DateOnly.FromDateTime(DateTime.Today);
        var gateway = new FakeSoapGateway();
        var options = TestOptions.Options();
        var client = new VinculosClient(options, gateway);
        using var cts = new CancellationTokenSource();
        var request = new RegistoVinculoRequest
        {
            NissTrabalhador = TestOptions.NissTrabalhador,
            DataNascimentoTrabalhador = new DateOnly(1990, 5, 6),
            DataInicioContrato = hoje.AddDays(10),
            Modalidade = ModalidadeContrato.TermoCerto,
            TipoPrestacao = TipoPrestacaoTrabalho.Teletrabalho,
            RemuneracaoBaseMensal = 1850.75m,
            Diuturnidades = 42.50m,
            TrabalhoPorTurnos = true
        };

        var result = await client.RegistarVinculoAsync(request, cts.Token);

        Assert.True(result.Sucesso);
        Assert.Equal(1, gateway.CallCount);
        Assert.Same(options.Value, gateway.LastOptions);
        Assert.Equal(cts.Token, gateway.LastCancellationToken);
        var payload = Assert.IsType<VinculoSoapPayload>(gateway.LastPayload);
        Assert.Equal(TestOptions.NissEmpregador, payload.NissEmpregador);
        Assert.Equal(TestOptions.NissTrabalhador, payload.NissTrabalhador);
        Assert.Equal("1990-05-06", payload.DataNascimento);
        Assert.Equal(hoje.AddDays(10).ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture), payload.DataInicio);
        Assert.Equal(2, payload.TipoContrato);
        Assert.Equal(2, payload.TipoPrestacao);
        Assert.Equal(1850.75m, payload.RemuneracaoBase);
        Assert.Equal(42.50m, payload.Diuturnidades);
    }

    [Fact]
    public async Task RegistarVinculo_NissInvalido_DeveLancarValidationExceptionSemChamarGateway()
    {
        var gateway = new FakeSoapGateway();
        var client = new VinculosClient(TestOptions.Options(validarRegrasLocalmente: true), gateway);
        var request = CriarVinculo() with { NissTrabalhador = "12345678901" };

        var ex = await Assert.ThrowsAsync<ValidationException>(() => client.RegistarVinculoAsync(request));

        Assert.Contains("NISS", ex.Message);
        Assert.Equal(0, gateway.CallCount);
    }

    [Fact]
    public async Task RegistarVinculo_DataPassadaSemJustificacao_DeveLancarValidationExceptionSemChamarGateway()
    {
        var gateway = new FakeSoapGateway();
        var client = new VinculosClient(TestOptions.Options(validarRegrasLocalmente: true), gateway);
        var request = CriarVinculo() with
        {
            DataInicioContrato = DateOnly.FromDateTime(DateTime.Today.AddDays(-5)),
            JustificacaoForaPrazo = null
        };

        var ex = await Assert.ThrowsAsync<ValidationException>(() => client.RegistarVinculoAsync(request));

        Assert.Contains("fora de prazo legal", ex.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(0, gateway.CallCount);
    }

    [Fact]
    public async Task RegistarVinculo_ValidacaoLocalDesativada_DeveChamarGatewayComDadosInvalidos()
    {
        var gateway = new FakeSoapGateway();
        var client = new VinculosClient(TestOptions.Options(validarRegrasLocalmente: false), gateway);
        var dataPassada = DateOnly.FromDateTime(DateTime.Today.AddDays(-30));
        var request = CriarVinculo() with
        {
            NissTrabalhador = "123",
            DataInicioContrato = dataPassada,
            JustificacaoForaPrazo = null
        };

        var result = await client.RegistarVinculoAsync(request);

        Assert.True(result.Sucesso);
        Assert.Equal(1, gateway.CallCount);
        Assert.Equal("123", gateway.LastPayload?.NissTrabalhador);
        Assert.Equal(
            dataPassada.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture),
            gateway.LastPayload?.DataInicio);
    }

    [Fact]
    public async Task RegistarVinculo_TokenCancelado_DeveSerEncaminhadoParaGateway()
    {
        using var cts = new CancellationTokenSource();
        cts.Cancel();
        var gateway = new FakeSoapGateway
        {
            Handler = (_, _, ct) =>
            {
                ct.ThrowIfCancellationRequested();
                return Task.FromResult(new VinculoSoapResponse { CodigoRetorno = "0" });
            }
        };
        var client = new VinculosClient(TestOptions.Options(), gateway);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => client.RegistarVinculoAsync(CriarVinculo(), cts.Token));

        Assert.Equal(1, gateway.CallCount);
        Assert.Equal(cts.Token, gateway.LastCancellationToken);
    }

    [Fact]
    public async Task RegistarVinculo_PedidoNulo_DeveLancarArgumentNullException()
    {
        var gateway = new FakeSoapGateway();
        var client = new VinculosClient(TestOptions.Options(), gateway);

        await Assert.ThrowsAsync<ArgumentNullException>(() => client.RegistarVinculoAsync(null!));

        Assert.Equal(0, gateway.CallCount);
    }

    [Fact]
    public void ConstrutorPublico_CriaClienteSemEfetuarChamadas()
    {
        var client = new VinculosClient(TestOptions.Options());

        Assert.IsAssignableFrom<IVinculosClient>(client);
    }

    [Fact]
    public void PayloadSoap_SerializaNoNamespaceEElementosEsperados()
    {
        var payload = new VinculoSoapPayload
        {
            NissEmpregador = TestOptions.NissEmpregador,
            NissTrabalhador = TestOptions.NissTrabalhador,
            DataNascimento = "1990-05-06",
            DataInicio = "2026-02-01",
            TipoContrato = 2,
            TipoPrestacao = 2,
            RemuneracaoBase = 1850.75m,
            Diuturnidades = 42.50m
        };
        var serializer = new DataContractSerializer(typeof(VinculoSoapPayload));
        using var stream = new MemoryStream();

        serializer.WriteObject(stream, payload);

        var xml = Encoding.UTF8.GetString(stream.ToArray());
        Assert.Contains("http://psi.seg-social.pt/vinculos", xml);
        Assert.Contains("<NissEmpregador>20000000006</NissEmpregador>", xml);
        Assert.Contains("<NissTrabalhador>12009876541</NissTrabalhador>", xml);
        Assert.Contains("<DataNascimento>1990-05-06</DataNascimento>", xml);
        Assert.Contains("<DataInicio>2026-02-01</DataInicio>", xml);
        Assert.Contains("<TipoContrato>2</TipoContrato>", xml);
        Assert.Contains("<TipoPrestacao>2</TipoPrestacao>", xml);
        Assert.Contains("<RemuneracaoBase>1850.75</RemuneracaoBase>", xml);
        Assert.Contains("<Diuturnidades>42.50</Diuturnidades>", xml);
    }

    private static RegistoVinculoRequest CriarVinculo() => new()
    {
        NissTrabalhador = TestOptions.NissTrabalhador,
        DataNascimentoTrabalhador = new DateOnly(1990, 1, 1),
        DataInicioContrato = DateOnly.FromDateTime(DateTime.Today.AddDays(5)),
        Modalidade = ModalidadeContrato.SemTermo,
        TipoPrestacao = TipoPrestacaoTrabalho.Presencial,
        RemuneracaoBaseMensal = 1500m
    };
}
