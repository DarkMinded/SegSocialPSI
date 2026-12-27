using System.ComponentModel.DataAnnotations;
using System.Net;
using System.Text;
using SegurancaSocial.PSi.Client.Domain;
using SegurancaSocial.PSi.Client.Services;

namespace SegurancaSocial.PSi.Client.Tests;

public class RestClientsTests
{
    [Fact]
    public async Task ComunicarRemuneracaoPermanente_QuandoApiRetorna204NoContent_DeveRetornarSucesso()
    {
        var handler = new StubHttpMessageHandler(new HttpResponseMessage(HttpStatusCode.NoContent));
        var factory = new StubHttpClientFactory(handler);
        var client = new RemuneracoesClient(factory, TestOptions.Options(validarRegrasLocalmente: false));

        var result = await client.ComunicarRemuneracaoPermanenteAsync(new RemuneracaoPermanenteRequest
        {
            NissTrabalhador = "12009876543",
            DataInicioEfeitos = new DateOnly(2026, 1, 1),
            ValorRemuneracaoBase = 2000m
        });

        Assert.True(result.Sucesso);
        Assert.Equal("204", result.CodigoRetorno);
        Assert.True(result.Dados);
        Assert.Empty(result.MensagensErro);
        Assert.Equal("PSiRestClient", Assert.Single(factory.RequestedNames));
    }

    [Fact]
    public async Task ComunicarRemuneracaoPermanente_QuandoApiRetorna200_DeveRetornarSucesso()
    {
        var handler = new StubHttpMessageHandler(new HttpResponseMessage(HttpStatusCode.OK));
        var client = new RemuneracoesClient(
            new StubHttpClientFactory(handler),
            TestOptions.Options());

        var result = await client.ComunicarRemuneracaoPermanenteAsync(CriarRemuneracao());

        Assert.True(result.Sucesso);
        Assert.Equal("200", result.CodigoRetorno);
        Assert.True(result.Dados);
    }

    [Fact]
    public async Task ComunicarRemuneracaoPermanente_QuandoApiRetornaErro_DeveRetornarFalhaComDetalhe()
    {
        var handler = new StubHttpMessageHandler(new HttpResponseMessage(HttpStatusCode.BadRequest)
        {
            Content = new StringContent("Remuneração inválida para o trabalhador.", Encoding.UTF8, "text/plain")
        });
        var client = new RemuneracoesClient(
            new StubHttpClientFactory(handler),
            TestOptions.Options());

        var result = await client.ComunicarRemuneracaoPermanenteAsync(CriarRemuneracao());

        Assert.False(result.Sucesso);
        Assert.Equal("400", result.CodigoRetorno);
        Assert.False(result.Dados);
        Assert.Equal("Remuneração inválida para o trabalhador.", Assert.Single(result.MensagensErro));
    }

    [Fact]
    public async Task ComunicarRemuneracaoPermanente_QuandoErroHttpNaoTemCorpo_DeveIndicarEstadoHttp()
    {
        var handler = new StubHttpMessageHandler(new HttpResponseMessage(HttpStatusCode.BadGateway)
        {
            Content = new StringContent("   ", Encoding.UTF8, "text/plain")
        });
        var client = new RemuneracoesClient(
            new StubHttpClientFactory(handler),
            TestOptions.Options());

        var result = await client.ComunicarRemuneracaoPermanenteAsync(CriarRemuneracao());

        Assert.False(result.Sucesso);
        Assert.Equal("502", result.CodigoRetorno);
        var mensagem = Assert.Single(result.MensagensErro);
        Assert.Contains("502", mensagem);
        Assert.Contains("Bad Gateway", mensagem);
    }

    [Fact]
    public async Task ComunicarRemuneracaoPermanente_DeveEnviarPayloadEUrlEsperados()
    {
        var handler = new StubHttpMessageHandler(new HttpResponseMessage(HttpStatusCode.NoContent));
        var client = new RemuneracoesClient(
            new StubHttpClientFactory(handler),
            TestOptions.Options());
        var request = new RemuneracaoPermanenteRequest
        {
            NissTrabalhador = TestOptions.NissTrabalhador,
            DataInicioEfeitos = new DateOnly(2026, 2, 3),
            ValorRemuneracaoBase = 1234.56m,
            ValorDiuturnidades = 78.90m,
            CodigoNaturezaRemuneracao = "R"
        };

        var result = await client.ComunicarRemuneracaoPermanenteAsync(request);

        Assert.True(result.Sucesso);
        var captured = Assert.Single(handler.Requests);
        Assert.Equal(HttpMethod.Post, captured.Method);
        Assert.Equal(
            "https://extwww.seg-social.pt/psi/api/comunicarRemuneracoesPermanentesTrabalhadorEntidadeEmpregadora",
            captured.AbsoluteUri);

        var json = captured.JsonBody();
        Assert.Equal(TestOptions.NissEmpregador, json.GetProperty("nissEntidadeEmpregadora").GetString());
        Assert.Equal(TestOptions.NissTrabalhador, json.GetProperty("nissTrabalhador").GetString());
        Assert.Equal("2026-02-03", json.GetProperty("dataInicioEfeitos").GetString());
        Assert.Equal(1234.56m, json.GetProperty("valorRemuneracaoBase").GetDecimal());
        Assert.Equal(78.90m, json.GetProperty("valorDiuturnidades").GetDecimal());
        Assert.Equal("R", json.GetProperty("natureza").GetString());
    }

    [Fact]
    public async Task ComunicarRemuneracaoPermanente_UsaNaturezaPermanentePorOmissao()
    {
        var handler = new StubHttpMessageHandler(new HttpResponseMessage(HttpStatusCode.NoContent));
        var client = new RemuneracoesClient(
            new StubHttpClientFactory(handler),
            TestOptions.Options());

        await client.ComunicarRemuneracaoPermanenteAsync(CriarRemuneracao());

        var json = Assert.Single(handler.Requests).JsonBody();
        Assert.Equal("P", json.GetProperty("natureza").GetString());
    }

    [Fact]
    public async Task ComunicarRemuneracaoPermanente_NissInvalido_DeveFalharLocalmenteSemChamarApi()
    {
        var handler = new StubHttpMessageHandler(new HttpResponseMessage(HttpStatusCode.NoContent));
        var client = new RemuneracoesClient(
            new StubHttpClientFactory(handler),
            TestOptions.Options(validarRegrasLocalmente: true));
        var request = CriarRemuneracao() with { NissTrabalhador = "12345678901" };

        var result = await client.ComunicarRemuneracaoPermanenteAsync(request);

        Assert.False(result.Sucesso);
        Assert.Equal("VALIDACAO_LOCAL", result.CodigoRetorno);
        Assert.False(result.Dados);
        Assert.Equal("NISS do trabalhador inválido.", Assert.Single(result.MensagensErro));
        Assert.Empty(handler.Requests);
    }

    [Fact]
    public async Task ComunicarRemuneracaoPermanente_RemuneracaoNaoPositiva_DeveFalharLocalmenteSemChamarApi()
    {
        var handler = new StubHttpMessageHandler(new HttpResponseMessage(HttpStatusCode.NoContent));
        var client = new RemuneracoesClient(
            new StubHttpClientFactory(handler),
            TestOptions.Options(validarRegrasLocalmente: true));
        var request = CriarRemuneracao() with { ValorRemuneracaoBase = 0m };

        var result = await client.ComunicarRemuneracaoPermanenteAsync(request);

        Assert.False(result.Sucesso);
        Assert.Equal("VALIDACAO_LOCAL", result.CodigoRetorno);
        Assert.Contains("remuneração base", Assert.Single(result.MensagensErro), StringComparison.OrdinalIgnoreCase);
        Assert.Empty(handler.Requests);
    }

    [Fact]
    public async Task ComunicarRemuneracaoPermanente_ValidacaoLocalDesativada_DeveChamarApiMesmoComNissInvalido()
    {
        var handler = new StubHttpMessageHandler(new HttpResponseMessage(HttpStatusCode.NoContent));
        var client = new RemuneracoesClient(
            new StubHttpClientFactory(handler),
            TestOptions.Options(validarRegrasLocalmente: false));
        var request = CriarRemuneracao() with { NissTrabalhador = "123" };

        var result = await client.ComunicarRemuneracaoPermanenteAsync(request);

        Assert.True(result.Sucesso);
        Assert.Single(handler.Requests);
    }

    [Fact]
    public async Task ConsultarPedidos_DeveConstruirQueryComFiltrosEClamps()
    {
        const string json = """
            {
              "paginaAtual": 2,
              "tamanhoPagina": 50,
              "totalRegistos": 120,
              "itens": [
                {
                  "numeroPedido": "PED-1",
                  "tipoOperacao": "REGISTO_VINCULO",
                  "estado": "APROVADO",
                  "dataSubmissao": "2026-01-15T10:30:00Z",
                  "nissTrabalhador": "12009876541"
                }
              ]
            }
            """;
        var handler = new StubHttpMessageHandler(RespostaJson(json));
        var factory = new StubHttpClientFactory(handler);
        var client = new ObrigacoesClient(factory, TestOptions.Options());
        var filtro = new FiltroPedidosRequest
        {
            NumPagina = 2,
            TamPagina = 999,
            EstadoPedido = "EM ANÁLISE",
            DataInicio = new DateOnly(2026, 1, 1),
            DataFim = new DateOnly(2026, 1, 31)
        };

        var result = await client.ConsultarPedidosAsync(filtro);

        Assert.True(result.Sucesso);
        Assert.Equal("200", result.CodigoRetorno);
        Assert.NotNull(result.Dados);
        Assert.Equal(2, result.Dados.PaginaAtual);
        Assert.Equal(50, result.Dados.TamanhoPagina);
        Assert.Equal(120, result.Dados.TotalRegistos);
        var pedido = Assert.Single(result.Dados.Itens);
        Assert.Equal("PED-1", pedido.NumeroPedido);
        Assert.Equal("REGISTO_VINCULO", pedido.TipoOperacao);
        Assert.Equal("APROVADO", pedido.Estado);
        Assert.Equal(new DateTime(2026, 1, 15, 10, 30, 0, DateTimeKind.Utc), pedido.DataSubmissao);
        Assert.Equal("12009876541", pedido.NissTrabalhador);

        var captured = Assert.Single(handler.Requests);
        Assert.Equal(HttpMethod.Get, captured.Method);
        Assert.Equal(
            "/psi/api/ConsultarPedidos?niss-empregador=20000000006&num-pagina=2&tam-pagina=50" +
            "&estado=EM%20AN%C3%81LISE&data-inicio=2026-01-01&data-fim=2026-01-31",
            captured.PathAndQuery);
        Assert.Equal("PSiRestClient", Assert.Single(factory.RequestedNames));
    }

    [Fact]
    public async Task ConsultarPedidos_SemFiltrosOpcionais_UsaApenasParametrosObrigatorios()
    {
        var handler = new StubHttpMessageHandler(RespostaJson(
            """{"paginaAtual":1,"tamanhoPagina":20,"totalRegistos":0,"itens":[]}"""));
        var client = new ObrigacoesClient(
            new StubHttpClientFactory(handler),
            TestOptions.Options());

        var result = await client.ConsultarPedidosAsync(new FiltroPedidosRequest());

        Assert.True(result.Sucesso);
        Assert.Empty(result.Dados!.Itens);
        Assert.Equal(
            "/psi/api/ConsultarPedidos?niss-empregador=20000000006&num-pagina=1&tam-pagina=20",
            Assert.Single(handler.Requests).PathAndQuery);
    }

    [Fact]
    public async Task ConsultarPedidos_NumPaginaMenorQueUm_TamPaginaMenorQueUm_SaoLimitados()
    {
        var handler = new StubHttpMessageHandler(RespostaJson(
            """{"paginaAtual":1,"tamanhoPagina":1,"totalRegistos":0,"itens":[]}"""));
        var client = new ObrigacoesClient(
            new StubHttpClientFactory(handler),
            TestOptions.Options());

        var result = await client.ConsultarPedidosAsync(new FiltroPedidosRequest
        {
            NumPagina = 0,
            TamPagina = 0
        });

        Assert.True(result.Sucesso);
        Assert.Equal(
            "/psi/api/ConsultarPedidos?niss-empregador=20000000006&num-pagina=1&tam-pagina=1",
            Assert.Single(handler.Requests).PathAndQuery);
    }

    [Fact]
    public async Task ConsultarPedidos_QuandoApiRetornaErro_DeveRetornarFalha()
    {
        var handler = new StubHttpMessageHandler(new HttpResponseMessage(HttpStatusCode.InternalServerError)
        {
            Content = new StringContent("Erro interno da PSi", Encoding.UTF8, "text/plain")
        });
        var client = new ObrigacoesClient(
            new StubHttpClientFactory(handler),
            TestOptions.Options());

        var result = await client.ConsultarPedidosAsync(new FiltroPedidosRequest());

        Assert.False(result.Sucesso);
        Assert.Equal("500", result.CodigoRetorno);
        Assert.Null(result.Dados);
        Assert.Equal("Erro interno da PSi", Assert.Single(result.MensagensErro));
    }

    [Fact]
    public async Task ConsultarPedidos_QuandoRespostaNaoEJson_DeveRetornarRespostaInvalida()
    {
        var handler = new StubHttpMessageHandler(RespostaJson("{ isto não é json"));
        var client = new ObrigacoesClient(
            new StubHttpClientFactory(handler),
            TestOptions.Options());

        var result = await client.ConsultarPedidosAsync(new FiltroPedidosRequest());

        Assert.False(result.Sucesso);
        Assert.Equal("RESPOSTA_INVALIDA", result.CodigoRetorno);
        Assert.Null(result.Dados);
        Assert.Contains("resposta", Assert.Single(result.MensagensErro), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task ConsultarPedidos_QuandoRespostaVazia_DeveRetornarRespostaInvalida()
    {
        var handler = new StubHttpMessageHandler(new HttpResponseMessage(HttpStatusCode.NoContent));
        var client = new ObrigacoesClient(
            new StubHttpClientFactory(handler),
            TestOptions.Options());

        var result = await client.ConsultarPedidosAsync(new FiltroPedidosRequest());

        Assert.False(result.Sucesso);
        Assert.Equal("RESPOSTA_INVALIDA", result.CodigoRetorno);
        Assert.Null(result.Dados);
        Assert.Single(result.MensagensErro);
    }

    [Fact]
    public async Task ConsultarPedidos_QuandoRespostaJsonNula_DeveRetornarRespostaInvalida()
    {
        var handler = new StubHttpMessageHandler(RespostaJson("null"));
        var client = new ObrigacoesClient(
            new StubHttpClientFactory(handler),
            TestOptions.Options());

        var result = await client.ConsultarPedidosAsync(new FiltroPedidosRequest());

        Assert.False(result.Sucesso);
        Assert.Equal("RESPOSTA_INVALIDA", result.CodigoRetorno);
        Assert.Null(result.Dados);
        Assert.Contains("vazia", Assert.Single(result.MensagensErro), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task ConsultarPedidos_DataInicioPosteriorADataFim_DeveFalharLocalmenteSemChamarApi()
    {
        var handler = new StubHttpMessageHandler(RespostaJson("{}"));
        var client = new ObrigacoesClient(
            new StubHttpClientFactory(handler),
            TestOptions.Options());

        var result = await client.ConsultarPedidosAsync(new FiltroPedidosRequest
        {
            DataInicio = new DateOnly(2026, 2, 1),
            DataFim = new DateOnly(2026, 1, 1)
        });

        Assert.False(result.Sucesso);
        Assert.Equal("VALIDACAO_LOCAL", result.CodigoRetorno);
        Assert.Null(result.Dados);
        Assert.Contains("data", Assert.Single(result.MensagensErro), StringComparison.OrdinalIgnoreCase);
        Assert.Empty(handler.Requests);
    }

    [Fact]
    public async Task UploadComprovativo_DeveEnviarFicheiroEmBase64ERetornarIdDocumento()
    {
        var conteudo = new byte[] { 1, 2, 3, 4, 250 };
        var handler = new StubHttpMessageHandler(new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent("DOC-123", Encoding.UTF8, "text/plain")
        });
        var factory = new StubHttpClientFactory(handler);
        var client = new ObrigacoesClient(factory, TestOptions.Options());
        var request = new UploadComprovativoRequest
        {
            NumeroPedido = "PED-2026-001",
            NomeFicheiro = "contrato.pdf",
            Conteudo = conteudo
        };

        var result = await client.UploadComprovativoAsync(request);

        Assert.True(result.Sucesso);
        Assert.Equal("200", result.CodigoRetorno);
        Assert.Equal("DOC-123", result.Dados);
        Assert.Empty(result.MensagensErro);

        var captured = Assert.Single(handler.Requests);
        Assert.Equal(HttpMethod.Post, captured.Method);
        Assert.Equal("https://extwww.seg-social.pt/psi/api/efetuarUploadFicheiro", captured.AbsoluteUri);
        var json = captured.JsonBody();
        Assert.Equal(TestOptions.NissEmpregador, json.GetProperty("nissEntidadeEmpregadora").GetString());
        Assert.Equal("PED-2026-001", json.GetProperty("numeroPedido").GetString());
        Assert.Equal("contrato.pdf", json.GetProperty("nomeFicheiro").GetString());
        Assert.Equal(Convert.ToBase64String(conteudo), json.GetProperty("ficheiroBase64").GetString());
        Assert.Equal("PSiRestClient", Assert.Single(factory.RequestedNames));
    }

    [Fact]
    public async Task UploadComprovativo_FicheiroInvalido_DeveLancarValidationExceptionSemChamarApi()
    {
        var handler = new StubHttpMessageHandler(new HttpResponseMessage(HttpStatusCode.OK));
        var client = new ObrigacoesClient(
            new StubHttpClientFactory(handler),
            TestOptions.Options(validarRegrasLocalmente: true));
        var request = new UploadComprovativoRequest
        {
            NumeroPedido = "PED-2026-001",
            NomeFicheiro = "malware.exe",
            Conteudo = [1, 2, 3]
        };

        await Assert.ThrowsAsync<ValidationException>(() => client.UploadComprovativoAsync(request));

        Assert.Empty(handler.Requests);
    }

    [Fact]
    public async Task UploadComprovativo_ValidacaoLocalDesativada_DeveEnviarMesmoFicheiroInvalido()
    {
        var handler = new StubHttpMessageHandler(new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent("DOC-X", Encoding.UTF8, "text/plain")
        });
        var client = new ObrigacoesClient(
            new StubHttpClientFactory(handler),
            TestOptions.Options(validarRegrasLocalmente: false));
        var request = new UploadComprovativoRequest
        {
            NumeroPedido = "PED-2026-001",
            NomeFicheiro = "malware.exe",
            Conteudo = []
        };

        var result = await client.UploadComprovativoAsync(request);

        Assert.True(result.Sucesso);
        Assert.Single(handler.Requests);
    }

    [Fact]
    public async Task UploadComprovativo_QuandoApiRetornaErro_DeveRetornarFalha()
    {
        var handler = new StubHttpMessageHandler(new HttpResponseMessage(HttpStatusCode.RequestEntityTooLarge)
        {
            Content = new StringContent("Ficheiro demasiado grande", Encoding.UTF8, "text/plain")
        });
        var client = new ObrigacoesClient(
            new StubHttpClientFactory(handler),
            TestOptions.Options());
        var request = new UploadComprovativoRequest
        {
            NumeroPedido = "PED-2026-001",
            NomeFicheiro = "contrato.pdf",
            Conteudo = [1, 2, 3]
        };

        var result = await client.UploadComprovativoAsync(request);

        Assert.False(result.Sucesso);
        Assert.Equal("413", result.CodigoRetorno);
        Assert.Null(result.Dados);
        Assert.Equal("Ficheiro demasiado grande", Assert.Single(result.MensagensErro));
    }

    private static RemuneracaoPermanenteRequest CriarRemuneracao() => new()
    {
        NissTrabalhador = TestOptions.NissTrabalhador,
        DataInicioEfeitos = new DateOnly(2026, 1, 1),
        ValorRemuneracaoBase = 2000m
    };

    private static HttpResponseMessage RespostaJson(string json) => new(HttpStatusCode.OK)
    {
        Content = new StringContent(json, Encoding.UTF8, "application/json")
    };
}
