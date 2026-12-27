# Plataforma de Processamento Salarial (.NET 8 / .NET 10)

Solução .NET com três pacotes NuGet para o fecho mensal de salários em Portugal:

| Pacote | Responsabilidade |
| --- | --- |
| `SegurancaSocial.PSi.Client` | Vínculos (SOAP) e remunerações/obrigações (REST) na PSi/Segurança Social. |
| `ProcessamentoSalarial.AT` | Geração do XML da DMR-AT (Declaração Mensal de Remunerações) para a Autoridade Tributária. |
| `ProcessamentoSalarial.Banca` | Geração do ficheiro SEPA ISO 20022 `pain.001.001.03` para pagamento de salários. |

Os dois geradores são bibliotecas puras, sem dependências externas, e todos os pacotes compilam para **.NET 8** e **.NET 10**.

## SegurancaSocial.PSi.Client

Cliente .NET para a **Plataforma de Serviços de Interoperabilidade (PSi)** da Segurança Social Portuguesa.

O pacote encapsula os serviços SOAP e REST usados na comunicação de vínculos, remunerações e obrigações, incluindo autenticação, validação local e políticas de resiliência HTTP.

> Este é um wrapper comunitário e não oficial. Confirme sempre o WSDL, os endpoints e as regras em vigor junto da documentação oficial da PSi/Segurança Social antes de utilizar em Produção.

### Funcionalidades

- **Vínculos (SOAP)** — `IVinculosClient.RegistarVinculoAsync` encapsula o `BasicHttpBinding`, o endpoint `registarVinculoTrabalhador` e o cabeçalho de autenticação.
- **Remunerações (REST)** — `IRemuneracoesClient.ComunicarRemuneracaoPermanenteAsync` comunica alterações permanentes de remuneração.
- **Obrigações (REST)** — `IObrigacoesClient.ConsultarPedidosAsync` e `IObrigacoesClient.UploadComprovativoAsync`.
- **Autenticação** — Basic Auth (`NISS:Password`) ou Bearer JWT, injetada automaticamente nos pedidos REST.
- **Ambiente de Qualidade** — falhas de rede entre as 12h00 e as 16h00 de Lisboa são traduzidas numa `InvalidOperationException` com indicação da janela de manutenção (horário de verão incluído).
- **Validação local** — NISS (algoritmo oficial de 11 dígitos), regras de prazo do Art.º 29.º, limites de ficheiro (3 MB; PDF/PNG/JPG/JPEG) e sanitização do nome do ficheiro.
- **Resiliência e DI** — `AddSegurancaSocialPSi` registra as opções validadas, o `HttpClient` nomeado `PSiRestClient` com `AddStandardResilienceHandler` e os clientes scoped.

### Instalação

```bash
dotnet add package SegurancaSocial.PSi.Client --version 1.0.0
```

### Configuração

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

#### Endpoints

| Ambiente | REST | SOAP |
| --- | --- | --- |
| Qualidade | `https://extwww.seg-social.pt/psi/api/` | `https://extservices.seg-social.pt/psi/ws/` |
| Produção | `https://app.seg-social.pt/psi/api/` | `https://app.seg-social.pt/psi/ws/` |

### Utilização

#### Registar um vínculo (SOAP)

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

#### Comunicar uma remuneração permanente (REST)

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

#### Consultar pedidos (REST)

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

#### Enviar um comprovativo (REST)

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

### Regras locais e comportamento

#### NISS

`PSiLegalValidator.IsNissValido` exige 11 dígitos ASCII, começados por `1` (singular) ou `2` (coletivo), e valida o dígito de controlo através dos pesos `29, 23, 19, 17, 13, 11, 7, 5, 3, 2` (incluindo o caso em que `9 - (soma % 11)` é negativo e fica `0`).

#### Art.º 29.º — comunicação fora de prazo

A validação local replica o comportamento do blueprint:

- contratos com início **hoje ou no futuro** são aceites;
- contratos já iniciados exigem `JustificacaoForaPrazo` não vazia;
- dispensa de justificação apenas quando o contrato começou **ontem** e é trabalho por turnos (`TrabalhoPorTurnos = true`) ou de muito curta duração (`Modalidade = MuitoCurtaDuracao`);
- NISS inválido, remuneração base não positiva, diuturnidades negativas, enumerações desconhecidas, data de nascimento futura ou início anterior/igual ao nascimento são rejeitados.

Trata-se de uma aproximação local e não de aconselhamento jurídico. Se as regras do seu caso de negócio forem diferentes, defina `ValidarRegrasLegaisLocalmente = false` e faça a validação na aplicação.

#### Ficheiros comprovativos

- Tamanho entre 1 byte e 3 MB (3 × 1024 × 1024 bytes).
- Extensões aceites: `.pdf`, `.png`, `.jpg`, `.jpeg` (sem distinção de maiúsculas/minúsculas).
- Nome com pelo menos um caractere e no máximo 100, sem separadores de caminho (`/`, `\`), caracteres de controlo ou caracteres inválidos em Windows/Linux.

#### Janela de manutenção do ambiente de Qualidade

No ambiente `Qualidade`, se um pedido REST falhar com `HttpRequestException` entre as 12h00 e as 16h00 no fuso `Europe/Lisbon`, o handler lança `InvalidOperationException` com o erro original em `InnerException`. Fora dessa janela, ou em `Producao`, a exceção original é propagada.

#### Resiliência

O `HttpClient` REST é registrado com `AddStandardResilienceHandler` (timeout total, timeout por tentativa, retry, circuit breaker e timeout do circuito). O cliente SOAP não usa essa pipeline.

## ProcessamentoSalarial.AT — DMR-AT

Biblioteca para gerar o **ficheiro XML único mensal da DMR-AT** (Declaração Mensal de Remunerações) por empresa/NIF, no namespace `ProcessamentoSalarial.AT.Dmr`.

```bash
dotnet add package ProcessamentoSalarial.AT --version 1.0.0
```

```csharp
using ProcessamentoSalarial.AT.Dmr;

var dmr = new DmrDeclaracaoXml
{
    Cabecalho = new DmrCabecalhoXml
    {
        NifEntidadePagadora = "509123456",
        Ano = 2026,
        Mes = 12,
        TipoDeclaracao = 1 // 1 = original; 2 = substituição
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
        }
    ]
};

string xmlDmr = DmrAtGenerator.GerarXml(dmr);
// dmr.Cabecalho.TotalRendimentos           == 2711.20m
// dmr.Cabecalho.TotalRetencoesIrs         == 485.00m
// dmr.Cabecalho.TotalContribuicoesObrigatorias == 275.00m
await File.WriteAllTextAsync("DMR_2026_12.xml", xmlDmr);
```

Comportamento:

- recalcula e preenche no cabeçalho os totais globais `TotalRendimentos`, `TotalRetencoesIrs` e `TotalContribuicoesObrigatorias` a partir de todas as linhas;
- serializa no namespace `http://www.portaldasfinancas.gov.pt/dmr`, com declaração XML, indentação e UTF-8 sem BOM;
- formata valores decimais com ponto decimal e duas casas (`F2`, cultura invariante), independentemente da cultura do processo;
- lança `ArgumentNullException`/`ArgumentException` para declaração, cabeçalho, beneficiários ou linhas nulos ou em falta.

## ProcessamentoSalarial.Banca — SEPA ISO 20022 (`pain.001.001.03`)

Biblioteca para gerar o **ficheiro bancário SEPA** de pagamento de salários, no namespace `ProcessamentoSalarial.Banca.Sepa`, usando `SvcLvl/Cd = SEPA`, `CtgyPurp/Cd = SALA`, `PmtMtd = TRF`, `ChrgBr = SLEV` e montantes em `EUR`.

```bash
dotnet add package ProcessamentoSalarial.Banca --version 1.0.0
```

```csharp
using ProcessamentoSalarial.Banca.Sepa;

var lote = new LotePagamentoSalarios
{
    IdMensagem = "SAL-202612-001",
    NomeEmpresaOrdenante = "Tecnologia & Soluções, Lda.",
    NifEmpresaOrdenante = "509123456",
    IbanContaEmpresa = "PT50 0002 0123 1234 5678 9015 4",
    BicBancoEmpresa = "CGDIPTPL",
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
        }
    ]
};

string xmlSepa = SepaSalaryGenerator.GerarXmlPain001(lote);
await File.WriteAllTextAsync("SEPA_Salarios_2026_12.xml", xmlSepa);
```

Comportamento e validações:

- valida o IBAN da empresa e de cada trabalhador com normalização (maiúsculas, sem espaços) e módulo 97 (ISO 13616); IBANs inválidos lançam `ArgumentException`;
- rejeita valores líquidos não positivos (`<= 0`), lotes nulos e transferências nulas;
- `SanitizarTexto` remove acentos/diacríticos e caracteres fora de letras/dígitos ASCII e de ` - . , / ( )`, aplica `Trim` e trunca ao limite SEPA (`MsgId`/`EndToEndId` 35, nomes 70, descritivo 140);
- normaliza o BIC para maiúsculas sem espaços e respeita a cultura invariante (`F2`) nos montantes;
- `LoteUnicoNoExtrato` controla `BtchBookg` (`true` por omissão);
- gera declaração XML, indentação e UTF-8 sem BOM; `CreDtTm` usa a hora UTC atual no formato `yyyy-MM-ddTHH:mm:ssZ`.

Ajudantes públicos: `SepaSalaryGenerator.NormalizarIban`, `SepaSalaryGenerator.IsIbanValido` e `SepaSalaryGenerator.SanitizarTexto`.

## Build, testes e empacotamento

Requisitos: SDK .NET 10 (os testes correm em `net10.0`; as bibliotecas compilam para `net8.0` e `net10.0`).

```bash
dotnet restore
dotnet build --configuration Release
dotnet test --configuration Release
dotnet pack SegurancaSocial.PSi.Client/SegurancaSocial.PSi.Client.csproj \
  --configuration Release --output ./nupkg
dotnet pack ProcessamentoSalarial.AT/ProcessamentoSalarial.AT.csproj \
  --configuration Release --output ./nupkg
dotnet pack ProcessamentoSalarial.Banca/ProcessamentoSalarial.Banca.csproj \
  --configuration Release --output ./nupkg
```

Cada pacote gera `.nupkg` e `.snupkg` (símbolos de depuração) e inclui este README. Os testes unitários usam xUnit; os testes PSi usam um `HttpMessageHandler` simulado, sem chamadas reais à Segurança Social, e os testes AT/SEPA validam o XML gerado offline.

## CI/CD (GitHub Actions)

O workflow [`.github/workflows/nuget-publish.yml`](.github/workflows/nuget-publish.yml):

1. restaura, compila em `Release` e corre os testes em `push`/`pull_request` para `main`;
2. quando é criada uma tag `v*` (por exemplo `v1.0.0`), empacota os três projetos com essa versão e publica `.nupkg` + `.snupkg` no NuGet.org usando Trusted Publishing (OIDC), sem API key de longa duração.

Configure no nuget.org uma política **Trusted Publishing** para o repositório GitHub `DarkMinded/SegSocialPSI` e o workflow `nuget-publish.yml`, com âmbito para os três pacotes. Defina também o segredo `NUGET_USER` no GitHub com o nome de perfil nuget.org. Os pacotes só são publicados a partir de tags; commits em `main` apenas validam a solução.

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
ProcessamentoSalarial.AT/
  Dmr/             DmrDeclaracaoXml, DmrAtGenerator
ProcessamentoSalarial.Banca/
  Sepa/            LotePagamentoSalarios, TransferenciaTrabalhador, SepaSalaryGenerator
ProcessamentoSalarial.Tests/
  DmrAtGeneratorTests.cs      totais, estrutura, cultura, entradas inválidas
  SepaSalaryGeneratorTests.cs estrutura pain.001, IBAN, sanitização, validações
.github/workflows/nuget-publish.yml
```

## Licença

Distribuído sob a licença MIT. Consulte [LICENSE](LICENSE).

## Limitações conhecidas

- O contrato SOAP (`registarVinculoTrabalhador`, payload e resposta) foi modelado a partir do blueprint; confirme os nomes dos elementos, o namespace e as ações SOAP contra o WSDL oficial no ambiente de Qualidade antes de Produção.
- Os testes não fazem chamadas reais à PSi; a camada de transporte WCF (`WcfVinculoSoapGateway`/`PSiVinculoSoapPortClient`) não é exercitada offline.
- As regras legais mudam com frequência; a validação local é uma conveniência, não substitui a validação da PSi.
- O esquema DMR-AT foi modelado a partir da documentação fornecida; valide o XML contra o XSD oficial da Autoridade Tributária antes de submeter declarações reais.
- O ficheiro SEPA gerado deve ser validado com o banco/portal de homebanking da empresa antes de uso produtivo, incluindo os limites de caracteres e os IBANs reais.
- O `CreDtTm` do SEPA usa o relógio UTC do sistema; para reprodutibilidade em testes, compare a estrutura e não o instante exato.
