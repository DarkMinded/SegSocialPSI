namespace SegurancaSocial.PSi.Client.Domain;

/// <summary>
/// Dados necessários para comunicar a admissão de um trabalhador à PSi.
/// </summary>
public sealed record RegistoVinculoRequest
{
    /// <summary>NISS do trabalhador (11 dígitos).</summary>
    public required string NissTrabalhador { get; init; }

    /// <summary>Data de nascimento do trabalhador.</summary>
    public required DateOnly DataNascimentoTrabalhador { get; init; }

    /// <summary>Data de início do contrato de trabalho.</summary>
    public required DateOnly DataInicioContrato { get; init; }

    /// <summary>Modalidade do contrato de trabalho.</summary>
    public required ModalidadeContrato Modalidade { get; init; }

    /// <summary>Tipo de prestação de trabalho.</summary>
    public required TipoPrestacaoTrabalho TipoPrestacao { get; init; }

    /// <summary>Remuneração base mensal, em euros.</summary>
    public required decimal RemuneracaoBaseMensal { get; init; }

    /// <summary>Valor mensal de diuturnidades, em euros.</summary>
    public decimal Diuturnidades { get; init; }

    /// <summary>Indica se o trabalho é prestado por turnos.</summary>
    public bool TrabalhoPorTurnos { get; init; }

    /// <summary>Justificação obrigatória quando a comunicação ocorre fora do prazo legal.</summary>
    public string? JustificacaoForaPrazo { get; init; }
}

/// <summary>
/// Dados para comunicar uma alteração permanente de remuneração de um trabalhador.
/// </summary>
public sealed record RemuneracaoPermanenteRequest
{
    /// <summary>NISS do trabalhador (11 dígitos).</summary>
    public required string NissTrabalhador { get; init; }

    /// <summary>Data em que a alteração de remuneração produz efeitos.</summary>
    public required DateOnly DataInicioEfeitos { get; init; }

    /// <summary>Nova remuneração base mensal, em euros.</summary>
    public required decimal ValorRemuneracaoBase { get; init; }

    /// <summary>Valor mensal de diuturnidades, em euros.</summary>
    public decimal ValorDiuturnidades { get; init; }

    /// <summary>Código de natureza da remuneração. Por omissão, <c>P</c> (permanente).</summary>
    public string CodigoNaturezaRemuneracao { get; init; } = "P";
}

/// <summary>
/// Filtro de consulta de pedidos submetidos à PSi.
/// </summary>
public sealed record FiltroPedidosRequest
{
    /// <summary>Número da página a consultar (a partir de 1).</summary>
    public int NumPagina { get; init; } = 1;

    /// <summary>Tamanho da página (1 a 50; a PSi limita o máximo a 50).</summary>
    public int TamPagina { get; init; } = 20;

    /// <summary>Estado do pedido, por exemplo <c>EM_ANALISE</c>, <c>APROVADO</c> ou <c>REJEITADO</c>.</summary>
    public string? EstadoPedido { get; init; }

    /// <summary>Data inicial do intervalo de submissão (inclusive).</summary>
    public DateOnly? DataInicio { get; init; }

    /// <summary>Data final do intervalo de submissão (inclusive).</summary>
    public DateOnly? DataFim { get; init; }
}

/// <summary>
/// Dados para anexar um comprovativo a um pedido existente.
/// </summary>
public sealed record UploadComprovativoRequest
{
    /// <summary>Número do pedido ao qual o comprovativo será associado.</summary>
    public required string NumeroPedido { get; init; }

    /// <summary>Nome do ficheiro, incluindo a extensão (PDF, PNG ou JPG/JPEG).</summary>
    public required string NomeFicheiro { get; init; }

    /// <summary>Conteúdo binário do ficheiro (máximo 3 MB).</summary>
    public required byte[] Conteudo { get; init; }
}
