using System.Text.Json;
using Microsoft.Extensions.Options;
using SegurancaSocial.PSi.Client.Configuration;
using SegurancaSocial.PSi.Client.Domain;
using SegurancaSocial.PSi.Client.Services;

namespace SegurancaSocial.PSi.Client.Tests;

internal sealed record CapturedRequest(
    HttpMethod Method,
    Uri? RequestUri,
    string? Body,
    IReadOnlyDictionary<string, string> Headers)
{
    public string AbsoluteUri => RequestUri?.AbsoluteUri ?? string.Empty;

    public string PathAndQuery => RequestUri?.PathAndQuery ?? string.Empty;

    public string? GetHeader(string name) => Headers.TryGetValue(name, out var value) ? value : null;

    public JsonElement JsonBody()
    {
        using var document = JsonDocument.Parse(Body ?? throw new InvalidOperationException("O pedido não tem corpo."));
        return document.RootElement.Clone();
    }
}

internal sealed class StubHttpMessageHandler : HttpMessageHandler
{
    private readonly Func<HttpRequestMessage, HttpResponseMessage> _responder;

    public StubHttpMessageHandler(Func<HttpRequestMessage, HttpResponseMessage> responder)
    {
        _responder = responder;
    }

    public StubHttpMessageHandler(HttpResponseMessage response)
        : this(_ => response)
    {
    }

    public List<CapturedRequest> Requests { get; } = [];

    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        var body = request.Content is null ? null : await request.Content.ReadAsStringAsync(cancellationToken);
        var headers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var header in request.Headers)
            headers[header.Key] = string.Join(",", header.Value);

        Requests.Add(new CapturedRequest(request.Method, request.RequestUri, body, headers));
        return _responder(request);
    }
}

internal sealed class StubHttpClientFactory : IHttpClientFactory
{
    private readonly HttpMessageHandler _handler;
    private readonly string _baseAddress;

    public StubHttpClientFactory(
        HttpMessageHandler handler,
        string baseAddress = "https://extwww.seg-social.pt/psi/api/")
    {
        _handler = handler;
        _baseAddress = baseAddress;
    }

    public List<string> RequestedNames { get; } = [];

    public HttpClient CreateClient(string name)
    {
        RequestedNames.Add(name);
        return new HttpClient(_handler, disposeHandler: false)
        {
            BaseAddress = new Uri(_baseAddress)
        };
    }
}

internal sealed class FixedTimeProvider(DateTimeOffset utcNow) : TimeProvider
{
    public override DateTimeOffset GetUtcNow() => utcNow;
}

internal static class TestOptions
{
    public const string NissEmpregador = "20000000006";
    public const string NissTrabalhador = "12009876541";
    public const string Password = "secret";

    public static PSiOptions Create(
        bool validarRegrasLocalmente = true,
        bool usarBearerToken = false,
        PSiAmbiente ambiente = PSiAmbiente.Qualidade,
        string nissEmpregador = NissEmpregador,
        string passwordOuToken = Password) => new()
    {
        Ambiente = ambiente,
        NissEntidadeEmpregadora = nissEmpregador,
        PasswordOuToken = passwordOuToken,
        UsarBearerToken = usarBearerToken,
        ValidarRegrasLegalmenteLocalmente = validarRegrasLocalmente
    };

    public static IOptions<PSiOptions> Options(
        bool validarRegrasLocalmente = true,
        bool usarBearerToken = false,
        PSiAmbiente ambiente = PSiAmbiente.Qualidade) =>
        Microsoft.Extensions.Options.Options.Create(Create(validarRegrasLocalmente, usarBearerToken, ambiente));
}

internal sealed class FakeSoapGateway : IPSiVinculoSoapGateway
{
    public Func<VinculoSoapPayload, PSiOptions, CancellationToken, Task<VinculoSoapResponse>> Handler { get; set; } =
        (_, _, _) => Task.FromResult(new VinculoSoapResponse { CodigoRetorno = "0", NumeroPedidoGerado = "PED-1" });

    public int CallCount { get; private set; }

    public VinculoSoapPayload? LastPayload { get; private set; }

    public PSiOptions? LastOptions { get; private set; }

    public CancellationToken LastCancellationToken { get; private set; }

    public Task<VinculoSoapResponse> RegistarVinculoAsync(
        VinculoSoapPayload request,
        PSiOptions options,
        CancellationToken ct)
    {
        CallCount++;
        LastPayload = request;
        LastOptions = options;
        LastCancellationToken = ct;
        return Handler(request, options, ct);
    }
}
