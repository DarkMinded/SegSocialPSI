using System.Net;
using System.Text;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using SegurancaSocial.PSi.Client.Configuration;
using SegurancaSocial.PSi.Client.Domain;
using SegurancaSocial.PSi.Client.Services;

namespace SegurancaSocial.PSi.Client.Tests;

public class ConfigurationTests
{
    [Fact]
    public void AddSegurancaSocialPSi_RegistaClientesEHttpClientConfigurado()
    {
        var services = new ServiceCollection();
        services.AddSegurancaSocialPSi(o =>
        {
            o.Ambiente = PSiAmbiente.Qualidade;
            o.NissEntidadeEmpregadora = TestOptions.NissEmpregador;
            o.PasswordOuToken = TestOptions.Password;
        });

        using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();

        Assert.IsType<VinculosClient>(scope.ServiceProvider.GetRequiredService<IVinculosClient>());
        Assert.IsType<RemuneracoesClient>(scope.ServiceProvider.GetRequiredService<IRemuneracoesClient>());
        Assert.IsType<ObrigacoesClient>(scope.ServiceProvider.GetRequiredService<IObrigacoesClient>());

        var factory = provider.GetRequiredService<IHttpClientFactory>();
        using var restClient = factory.CreateClient(PSiHttpClientNames.Rest);
        Assert.Equal("https://extwww.seg-social.pt/psi/api/", restClient.BaseAddress?.AbsoluteUri);
    }

    [Fact]
    public void AddSegurancaSocialPSi_ClientesSaoScoped()
    {
        var services = new ServiceCollection();
        services.AddSegurancaSocialPSi(o =>
        {
            o.NissEntidadeEmpregadora = TestOptions.NissEmpregador;
            o.PasswordOuToken = TestOptions.Password;
        });
        using var provider = services.BuildServiceProvider();

        using var scope1 = provider.CreateScope();
        using var scope2 = provider.CreateScope();

        Assert.Same(
            scope1.ServiceProvider.GetRequiredService<IRemuneracoesClient>(),
            scope1.ServiceProvider.GetRequiredService<IRemuneracoesClient>());
        Assert.NotSame(
            scope1.ServiceProvider.GetRequiredService<IRemuneracoesClient>(),
            scope2.ServiceProvider.GetRequiredService<IRemuneracoesClient>());
    }

    [Theory]
    [InlineData("20001234567", "secret", PSiAmbiente.Qualidade)]
    [InlineData("20000000006", "", PSiAmbiente.Qualidade)]
    [InlineData("20000000006", "   ", PSiAmbiente.Qualidade)]
    [InlineData("20000000006", "secret", (PSiAmbiente)99)]
    public void AddSegurancaSocialPSi_OpcoesInvalidas_FalhamNaValidacao(
        string niss,
        string password,
        PSiAmbiente ambiente)
    {
        var services = new ServiceCollection();
        services.AddSegurancaSocialPSi(o =>
        {
            o.NissEntidadeEmpregadora = niss;
            o.PasswordOuToken = password;
            o.Ambiente = ambiente;
        });
        using var provider = services.BuildServiceProvider();

        Assert.Throws<OptionsValidationException>(
            () => provider.GetRequiredService<IOptions<PSiOptions>>().Value);
    }

    [Fact]
    public void AddSegurancaSocialPSi_OpcoesValidas_SaoAceites()
    {
        var services = new ServiceCollection();
        services.AddSegurancaSocialPSi(o =>
        {
            o.NissEntidadeEmpregadora = TestOptions.NissEmpregador;
            o.PasswordOuToken = TestOptions.Password;
        });
        using var provider = services.BuildServiceProvider();

        var options = provider.GetRequiredService<IOptions<PSiOptions>>().Value;

        Assert.Equal(TestOptions.NissEmpregador, options.NissEntidadeEmpregadora);
        Assert.Equal(PSiAmbiente.Qualidade, options.Ambiente);
        Assert.True(options.ValidarRegrasLegalmenteLocalmente);
    }

    [Fact]
    public void AddSegurancaSocialPSi_ArgumentosNulos_DevemLancarArgumentNullException()
    {
        Assert.Throws<ArgumentNullException>(
            "services",
            () => ServiceCollectionExtensions.AddSegurancaSocialPSi(null!, _ => { }));

        var services = new ServiceCollection();
        Assert.Throws<ArgumentNullException>(
            "configure",
            () => services.AddSegurancaSocialPSi(null!));
    }

    [Fact]
    public void Endpoints_DevemCorresponderAoAmbiente()
    {
        var qualidade = TestOptions.Create(ambiente: PSiAmbiente.Qualidade);
        Assert.Equal("https://extwww.seg-social.pt/psi/api/", qualidade.BaseUrlRest);
        Assert.Equal("https://extservices.seg-social.pt/psi/ws/", qualidade.BaseUrlSoap);

        var producao = TestOptions.Create(ambiente: PSiAmbiente.Producao);
        Assert.Equal("https://app.seg-social.pt/psi/api/", producao.BaseUrlRest);
        Assert.Equal("https://app.seg-social.pt/psi/ws/", producao.BaseUrlSoap);
    }

    [Theory]
    [InlineData(false, "Basic " + "MjAwMDAwMDAwMDY6c2VjcmV0")] // 20000000006:secret
    [InlineData(true, "Bearer token-jwt")]
    public void Authorization_CriaCabecalhoBasicOuBearer(bool usarBearer, string esperado)
    {
        var options = TestOptions.Create(usarBearerToken: usarBearer, passwordOuToken: usarBearer ? "token-jwt" : TestOptions.Password);

        Assert.Equal(esperado, PSiAuthorization.CreateHeaderValue(options));
    }

    [Fact]
    public async Task HttpClientConfigurado_EnviaBasicAuthComCredenciais()
    {
        var handler = new StubHttpMessageHandler(new HttpResponseMessage(HttpStatusCode.NoContent));
        var services = new ServiceCollection();
        services.AddSegurancaSocialPSi(o =>
        {
            o.Ambiente = PSiAmbiente.Qualidade;
            o.NissEntidadeEmpregadora = TestOptions.NissEmpregador;
            o.PasswordOuToken = "p@ss:word";
        });
        services.AddHttpClient(PSiHttpClientNames.Rest).ConfigurePrimaryHttpMessageHandler(() => handler);
        using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();
        var client = scope.ServiceProvider.GetRequiredService<IRemuneracoesClient>();

        var result = await client.ComunicarRemuneracaoPermanenteAsync(CriarRemuneracaoValida());

        Assert.True(result.Sucesso);
        var captured = Assert.Single(handler.Requests);
        var esperado = "Basic " + Convert.ToBase64String(
            Encoding.UTF8.GetBytes($"{TestOptions.NissEmpregador}:p@ss:word"));
        Assert.Equal(esperado, captured.GetHeader("Authorization"));
        Assert.Equal(
            "https://extwww.seg-social.pt/psi/api/comunicarRemuneracoesPermanentesTrabalhadorEntidadeEmpregadora",
            captured.AbsoluteUri);
    }

    [Fact]
    public async Task HttpClientConfigurado_EnviaBearerTokenQuandoConfigurado()
    {
        var handler = new StubHttpMessageHandler(new HttpResponseMessage(HttpStatusCode.NoContent));
        var services = new ServiceCollection();
        services.AddSegurancaSocialPSi(o =>
        {
            o.Ambiente = PSiAmbiente.Qualidade;
            o.NissEntidadeEmpregadora = TestOptions.NissEmpregador;
            o.PasswordOuToken = "jwt-token-123";
            o.UsarBearerToken = true;
        });
        services.AddHttpClient(PSiHttpClientNames.Rest).ConfigurePrimaryHttpMessageHandler(() => handler);
        using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();
        var client = scope.ServiceProvider.GetRequiredService<IRemuneracoesClient>();

        var result = await client.ComunicarRemuneracaoPermanenteAsync(CriarRemuneracaoValida());

        Assert.True(result.Sucesso);
        Assert.Equal("Bearer jwt-token-123", Assert.Single(handler.Requests).GetHeader("Authorization"));
    }

    [Theory]
    [InlineData("2026-01-15T11:59:00Z", PSiAmbiente.Qualidade, false)] // 11:59 em Lisboa (inverno)
    [InlineData("2026-01-15T12:00:00Z", PSiAmbiente.Qualidade, true)]  // 12:00 em Lisboa
    [InlineData("2026-01-15T15:59:00Z", PSiAmbiente.Qualidade, true)]  // 15:59 em Lisboa
    [InlineData("2026-01-15T16:00:00Z", PSiAmbiente.Qualidade, false)] // 16:00 em Lisboa
    [InlineData("2026-07-15T11:30:00Z", PSiAmbiente.Qualidade, true)]  // 12:30 em Lisboa (verão, UTC+1)
    [InlineData("2026-07-15T15:30:00Z", PSiAmbiente.Qualidade, false)] // 16:30 em Lisboa (verão, UTC+1)
    [InlineData("2026-01-15T13:00:00Z", PSiAmbiente.Producao, false)]
    public async Task HandlerDeAutenticacao_FalhaHttpDuranteJanelaDeManutencao_DeveIndicarIndisponibilidade(
        string utcNow,
        PSiAmbiente ambiente,
        bool esperaJanelaDeManutencao)
    {
        var inner = new StubHttpMessageHandler(_ => throw new HttpRequestException("falha de rede"));
        var options = Microsoft.Extensions.Options.Options.Create(
            TestOptions.Create(ambiente: ambiente));
        var timeProvider = new FixedTimeProvider(DateTimeOffset.Parse(
            utcNow,
            System.Globalization.CultureInfo.InvariantCulture,
            System.Globalization.DateTimeStyles.AssumeUniversal));
        var handler = new PSiAuthAndMaintenanceHandler(options, timeProvider)
        {
            InnerHandler = inner
        };
        using var invoker = new HttpMessageInvoker(handler);

        async Task Enviar()
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, "https://example.test/psi");
            using var response = await invoker.SendAsync(request, CancellationToken.None);
        }

        if (esperaJanelaDeManutencao)
        {
            var ex = await Assert.ThrowsAsync<InvalidOperationException>(Enviar);
            Assert.IsType<HttpRequestException>(ex.InnerException);
            Assert.Contains("Qualidade", ex.Message);
            Assert.Contains("12h00", ex.Message);
            Assert.Contains("16h00", ex.Message);
        }
        else
        {
            await Assert.ThrowsAsync<HttpRequestException>(Enviar);
        }
    }

    private static RemuneracaoPermanenteRequest CriarRemuneracaoValida() => new()
    {
        NissTrabalhador = TestOptions.NissTrabalhador,
        DataInicioEfeitos = new DateOnly(2026, 1, 1),
        ValorRemuneracaoBase = 2000m
    };
}
