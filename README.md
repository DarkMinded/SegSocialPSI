# SegurancaSocial.PSi.Client

Cliente .NET para a **Plataforma de Serviços de Interoperabilidade (PSi)** da Segurança Social Portuguesa, com suporte para **.NET 8** e **.NET 10**.

O pacote encapsula os serviços SOAP e REST usados na comunicação de vínculos, remunerações e obrigações, incluindo autenticação, validação local e políticas de resiliência HTTP.

> Este é um wrapper comunitário e não oficial. Confirme sempre o WSDL, os endpoints e as regras em vigor junto da documentação oficial da PSi/Segurança Social antes de utilizar em Produção.

## Funcionalidades

- **Vínculos (SOAP)** — `IVinculosClient.RegistarVinculoAsync` encapsula o `BasicHttpBinding`, o endpoint `registarVinculoTrabalhador` e o cabeçalho de autenticação.
- **Remunerações (REST)** — `IRemuneracoesClient.ComunicarRemuneracaoPermanenteAsync` comunica alterações permanentes de remuneração.
- **Obrigações (REST)** — `IObrigacoesClient.ConsultarPedidosAsync` e `IObrigacoesClient.UploadComprovativoAsync`.
- **Autenticação** — Basic Auth (`NISS:Password`) ou Bearer JWT, injetada automaticamente nos pedidos REST.
- **Ambiente de Qualidade** — falhas de rede entre as 12h00 e as 16h00 de Lisboa são traduzidas numa `InvalidOperationException` com indicação da janela de manutenção (horário de verão incluído).
- **Validação local** — NISS (algoritmo oficial de 11 dígitos), regras de prazo do Art.º 29.º, limites de ficheiro (3 MB; PDF/PNG/JPG/JPEG) e sanitização do nome do ficheiro.
- **Resiliência e DI** — `AddSegurancaSocialPSi` registra as opções validadas, o `HttpClient` nomeado `PSiRestClient` com `AddStandardResilienceHandler` e os clientes scoped.

## Instalação

```bash
dotnet add package SegurancaSocial.PSi.Client --version 1.0.0
```

## Configuração

```csharp
using SegurancaSocial.PSi.Client.Configuration;

builder.Services.AddSegurancaSocialPSi(options =>
{
    options.Ambiente = PSiAmbiente.Qualidade;
    options.NissEntidadeEmpregadora = builder.Configuration["PSi:Niss"]!;
    options.PasswordOuToken = builder.Configuration["PSi:Password"]!;

    // Opcional:
    // options.UsarBearerToken = true;
    // options.ValidarRegrasLegaisLocalmente = false;
});
```

As opções são validadas quando são resolvidas e no arranque do host (`ValidateOnStart`): o NISS da entidade empregadora tem de ser válido, a palavra-passe/token não pode ser vazia e o ambiente tem de ser conhecido.

| Opção | Omissão | Descrição |
| --- | --- | --- |
| `Ambiente` | `Qualidade` | `Qualidade` ou `Producao`; determina os endpoints REST e SOAP. |
| `NissEntidadeEmpregadora` | obrigatório | NISS da entidade empregadora (11 dígitos com dígito de controlo válido). |
| `PasswordOuToken` | obrigatório | Palavra-passe (Basic) ou token JWT (Bearer). |
| `UsarBearerToken` | `false` | Usa `Authorization: Bearer` em vez de Basic Auth. |
| `ValidarRegrasLegaisLocalmente` | `true` | Executa as validações locais antes de chamar a PSi. |

### Endpoints

| Ambiente | REST | SOAP |
| --- | --- | --- |
| Qualidade | `https://extwww.seg-social.pt/psi/api/` | `https://extservices.seg-social.pt/psi/ws/` |
| Produção | `https://app.seg-social.pt/psi/api/` | `https://app.seg-social.pt/psi/ws/` |

## Utilização

### Registar um vínculo (SOAP)

```csharp
using System.ComponentModel.DataAnnotations;
using SegurancaSocial.PSi.Client.Domain;
using SegurancaSocial.PSi.Client.Services;

public sealed class ExemploVinculos(IVinculosClient vinculos)
{
    public async Task<string?> RegistarAsync(CancellationToken ct = default)
    {
        var pedido = new RegistoVinculoRequest
        {
            NissTrabalhador = "12009876541",
            DataNascimentoTrabalhador = new DateOnly(1990, 1, 1),
            DataInicioContrato = DateOnly.FromDateTime(DateTime.Today.AddDays(5)),
            Modalidade = ModalidadeContrato.SemTermo,
            TipoPrestacao = TipoPrestacaoTrabalho.Presencial,
            RemuneracaoBaseMensal = 1500m
        };

        try
        {
            var resultado = await vinculos.RegistarVinculoAsync(pedido, ct);
            if (resultado.Sucesso)
                return resultado.Dados; // número de pedido gerado (códigos "0" ou "1")

            throw new InvalidOperationException(string.Join(" | ", resultado.MensagensErro));
        }
        catch (ValidationException ex)
        {
            // Regra local (NISS, prazo, etc.) não cumprida; a PSi não foi chamada.
            throw new InvalidOperationException($"Pedido inválido: {ex.Message}", ex);
        }
    }
}
```

### Comunicar uma remuneração permanente (REST)

```csharp
var resultado = await remuneracoes.ComunicarRemuneracaoPermanenteAsync(
    new RemuneracaoPermanenteRequest
    {
        NissTrabalhador = "12009876541",
        DataInicioEfeitos = new DateOnly(2026, 2, 1),
        ValorRemuneracaoBase = 1850.75m,
        ValorDiuturnidades = 42.50m,
        CodigoNaturezaRemuneracao = "P"
    },
    ct);

if (!resultado.Sucesso)
{
    // Inclui "VALIDACAO_LOCAL" (validação local) ou o código HTTP devolvido pela PSi.
    Console.Error.WriteLine($"{resultado.CodigoRetorno}: {string.Join(" | ", resultado.MensagensErro)}");
}
```

`204 No Content` e qualquer resposta `2xx` são considerados sucesso. Falhas de validação local devolvem `Sucesso = false` e `CodigoRetorno = "VALIDACAO_LOCAL"`.

### Consultar pedidos (REST)

```csharp
var filtro = new FiltroPedidosRequest
{
    NumPagina = 1,
    TamPagina = 20,
    EstadoPedido = "EM_ANALISE",
    DataInicio = new DateOnly(2026, 1, 1),
    DataFim = new DateOnly(2026, 1, 31)
};

var resultado = await obrigacoes.ConsultarPedidosAsync(filtro, ct);
if (resultado.Sucesso && resultado.Dados is { } pagina)
{
    foreach (var pedido in pagina.Itens)
        Console.WriteLine($"{pedido.NumeroPedido} — {pedido.Estado}");
}
else
{
    // "VALIDACAO_LOCAL" (intervalo de datas inválido), "RESPOSTA_INVALIDA" ou código HTTP.
    Console.Error.WriteLine($"{resultado.CodigoRetorno}: {string.Join(" | ", resultado.MensagensErro)}");
}
```

- `NumPagina` é limitado a `>= 1`; `TamPagina` é limitado ao intervalo `1..50`.
- `EstadoPedido` e os restantes parâmetros são codificados corretamente para URL.
- Respostas sem JSON válido ou vazias devolvem `RESPOSTA_INVALIDA`.

### Enviar um comprovativo (REST)

```csharp
var pedido = new UploadComprovativoRequest
{
    NumeroPedido = "PED-2026-001",
    NomeFicheiro = "comprovativo.pdf",
    Conteudo = await File.ReadAllBytesAsync(caminhoDoFicheiro, ct)
};

var resultado = await obrigacoes.UploadComprovativoAsync(pedido, ct);
string? idDocumento = resultado.Dados;
```

Com a validação local ativa, ficheiros vazios, com mais de 3 MB, com extensão não permitida ou com nomes de ficheiro não seguros lançam `ValidationException` antes de qualquer chamada à PSi.

## Regras locais e comportamento

### NISS

`PSiLegalValidator.IsNissValido` exige 11 dígitos ASCII, começados por `1` (singular) ou `2` (coletivo), e valida o dígito de controlo através dos pesos `29, 23, 19, 17, 13, 11, 7, 5, 3, 2` (incluindo o caso em que `9 - (soma % 11)` é negativo e fica `0`).

### Art.º 29.º — comunicação fora de prazo

A validação local replica o comportamento do blueprint:

- contratos com início **hoje ou no futuro** são aceites;
- contratos já iniciados exigem `JustificacaoForaPrazo` não vazia;
- dispensa de justificação apenas quando o contrato começou **ontem** e é trabalho por turnos (`TrabalhoPorTurnos = true`) ou de muito curta duração (`Modalidade = MuitoCurtaDuracao`);
- NISS inválido, remuneração base não positiva, diuturnidades negativas, enumerações desconhecidas, data de nascimento futura ou início anterior/igual ao nascimento são rejeitados.

Trata-se de uma aproximação local e não de aconselhamento jurídico. Se as regras do seu caso de negócio forem diferentes, defina `ValidarRegrasLegaisLocalmente = false` e faça a validação na aplicação.

### Ficheiros comprovativos

- Tamanho entre 1 byte e 3 MB (3 × 1024 × 1024 bytes).
- Extensões aceites: `.pdf`, `.png`, `.jpg`, `.jpeg` (sem distinção de maiúsculas/minúsculas).
- Nome com pelo menos um caractere e no máximo 100, sem separadores de caminho (`/`, `\`), caracteres de controlo ou caracteres inválidos em Windows/Linux.

### Janela de manutenção do ambiente de Qualidade

No ambiente `Qualidade`, se um pedido REST falhar com `HttpRequestException` entre as 12h00 e as 16h00 no fuso `Europe/Lisbon`, o handler lança `InvalidOperationException` com o erro original em `InnerException`. Fora dessa janela, ou em `Producao`, a exceção original é propagada.

### Resiliência

O `HttpClient` REST é registrado com `AddStandardResilienceHandler` (timeout total, timeout por tentativa, retry, circuit breaker e timeout do circuito). O cliente SOAP não usa essa pipeline.

## Build, testes e empacotamento

Requisitos: SDK .NET 10 (os testes correm em `net10.0`; a biblioteca compila para `net8.0` e `net10.0`).

```bash
dotnet restore
dotnet build --configuration Release
dotnet test --configuration Release
dotnet pack SegurancaSocial.PSi.Client/SegurancaSocial.PSi.Client.csproj \
  --configuration Release --output ./nupkg
```

O pacote gera `.nupkg` e `.snupkg` (símbolos de depuração). Os testes unitários usam xUnit e um `HttpMessageHandler` simulado, sem chamadas reais à Segurança Social.

## CI/CD (GitHub Actions)

O workflow [`.github/workflows/nuget-publish.yml`](.github/workflows/nuget-publish.yml):

1. restaura, compila em `Release` e corre os testes em `push`/`pull_request` para `main`;
2. quando é criada uma tag `v*` (por exemplo `v1.0.0`), empacota com essa versão e publica `.nupkg` + `.snupkg` no NuGet.org.

Configure o segredo `NUGET_API_KEY` no repositório GitHub. O pacote só é publicado a partir de tags; commits em `main` apenas validam a solução.

## Estrutura

```text
SegurancaSocial.PSi.Client/
  Configuration/   PSiOptions, validação, autenticação/manutenção, registo DI
  Domain/          DTOs, enums, PSiResult, PaginatedResult, PSiLegalValidator
  Services/        IVinculosClient/IVinculos SOAP, IRemuneracoesClient, IObrigacoesClient
SegurancaSocial.PSi.Client.Tests/
  PSiLegalValidatorTests.cs   NISS, prazos, remunerações, ficheiros
  RestClientsTests.cs         payloads, respostas, erros, clamps
  VinculosClientTests.cs      mapeamento SOAP, validação, cancelamento
  ConfigurationTests.cs       DI, opções, Basic/Bearer, janela de manutenção
.github/workflows/nuget-publish.yml
```

## Limitações conhecidas

- O contrato SOAP (`registarVinculoTrabalhador`, payload e resposta) foi modelado a partir do blueprint; confirme os nomes dos elementos, o namespace e as ações SOAP contra o WSDL oficial no ambiente de Qualidade antes de Produção.
- Os testes não fazem chamadas reais à PSi; a camada de transporte WCF (`WcfVinculoSoapGateway`/`PSiVinculoSoapPortClient`) não é exercitada offline.
- As regras legais mudam com frequência; a validação local é uma conveniência, não substitui a validação da PSi.
