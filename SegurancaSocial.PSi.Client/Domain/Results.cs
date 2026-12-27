namespace SegurancaSocial.PSi.Client.Domain;

/// <summary>
/// Resultado de uma operação sobre a PSi.
/// </summary>
/// <typeparam name="T">Tipo dos dados devolvidos em caso de sucesso.</typeparam>
/// <param name="Sucesso">Indica se a operação foi aceite pela PSi ou validada localmente com sucesso.</param>
/// <param name="CodigoRetorno">Código devolvido pela PSi, o código HTTP ou <c>VALIDACAO_LOCAL</c>/<c>RESPOSTA_INVALIDA</c>.</param>
/// <param name="Dados">Dados devolvidos pela operação, quando existam.</param>
/// <param name="MensagensErro">Mensagens de erro devolvidas pela PSi ou pela validação local.</param>
public sealed record PSiResult<T>(
    bool Sucesso,
    string CodigoRetorno,
    T? Dados,
    IReadOnlyList<string> MensagensErro);

/// <summary>
/// Página de resultados de uma consulta à PSi.
/// </summary>
/// <typeparam name="T">Tipo dos registos contidos na página.</typeparam>
/// <param name="PaginaAtual">Número da página atual.</param>
/// <param name="TamanhoPagina">Tamanho da página solicitado.</param>
/// <param name="TotalRegistos">Total de registos disponíveis.</param>
/// <param name="Itens">Registos da página atual.</param>
public sealed record PaginatedResult<T>(
    int PaginaAtual,
    int TamanhoPagina,
    int TotalRegistos,
    IReadOnlyList<T> Itens);

/// <summary>
/// Resumo de um pedido submetido à PSi.
/// </summary>
/// <param name="NumeroPedido">Número identificador do pedido.</param>
/// <param name="TipoOperacao">Tipo de operação submetida.</param>
/// <param name="Estado">Estado atual do pedido.</param>
/// <param name="DataSubmissao">Data e hora de submissão do pedido.</param>
/// <param name="NissTrabalhador">NISS do trabalhador associado, quando aplicável.</param>
public sealed record PedidoResumoDto(
    string NumeroPedido,
    string TipoOperacao,
    string Estado,
    DateTime DataSubmissao,
    string? NissTrabalhador);
