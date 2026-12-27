using System.ComponentModel.DataAnnotations;

namespace SegurancaSocial.PSi.Client.Domain;

/// <summary>
/// Validação local das regras de negócio e dos limites técnicos da PSi.
/// </summary>
public static partial class PSiLegalValidator
{
    private static readonly string[] ExtensoesPermitidas = [".pdf", ".png", ".jpg", ".jpeg"];
    private static readonly int[] PesosNiss = [29, 23, 19, 17, 13, 11, 7, 5, 3, 2];
    private static readonly char[] CaracteresInvalidosNomeFicheiro = Path.GetInvalidFileNameChars()
        .Concat(['/', '\\', ':', '*', '?', '"', '<', '>', '|'])
        .Distinct()
        .ToArray();

    private const int TamanhoMaximoBytes = 3 * 1024 * 1024;
    private const int TamanhoMaximoNomeFicheiro = 100;

    /// <summary>
    /// Valida o algoritmo oficial de 11 dígitos do NISS português.
    /// </summary>
    /// <param name="niss">NISS a validar.</param>
    /// <returns><see langword="true"/> se o NISS for válido; caso contrário, <see langword="false"/>.</returns>
    public static bool IsNissValido(string? niss)
    {
        if (string.IsNullOrWhiteSpace(niss) || niss.Length != 11)
            return false;

        if (niss[0] != '1' && niss[0] != '2')
            return false;

        for (var i = 0; i < niss.Length; i++)
        {
            if (!char.IsAsciiDigit(niss[i]))
                return false;
        }

        var soma = 0;
        for (var i = 0; i < PesosNiss.Length; i++)
            soma += (niss[i] - '0') * PesosNiss[i];

        var digitoControlo = 9 - (soma % 11);
        if (digitoControlo < 0)
            digitoControlo = 0;

        return digitoControlo == niss[10] - '0';
    }

    /// <summary>
    /// Valida os dados de um pedido de registo de vínculo e o cumprimento do prazo legal.
    /// </summary>
    /// <remarks>
    /// Para contratos já iniciados, exige <see cref="RegistoVinculoRequest.JustificacaoForaPrazo"/>,
    /// exceto quando o início ocorreu no dia anterior e se trate de trabalho por turnos ou de
    /// contrato de muito curta duração. Contratos com início hoje ou no futuro são aceites.
    /// </remarks>
    /// <param name="req">Pedido a validar.</param>
    /// <exception cref="ValidationException">Lançada quando o pedido contém dados inválidos ou está fora do prazo sem justificação.</exception>
    public static void ValidarVinculo(RegistoVinculoRequest req)
    {
        ArgumentNullException.ThrowIfNull(req);

        ValidarDadosBasicosVinculo(req);
        var hoje = DateOnly.FromDateTime(DateTime.Today);
        ValidarDatasVinculo(req, hoje);
        ValidarPrazoVinculo(req, hoje);
    }

    private static void ValidarDadosBasicosVinculo(RegistoVinculoRequest req)
    {
        if (!IsNissValido(req.NissTrabalhador))
            throw new ValidationException($"O NISS '{req.NissTrabalhador}' é inválido.");

        if (req.RemuneracaoBaseMensal <= 0)
            throw new ValidationException("A remuneração base deve ser superior a zero.");

        if (req.Diuturnidades < 0)
            throw new ValidationException("As diuturnidades não podem ser negativas.");

        if (!Enum.IsDefined(req.Modalidade))
            throw new ValidationException("A modalidade do contrato é inválida.");

        if (!Enum.IsDefined(req.TipoPrestacao))
            throw new ValidationException("O tipo de prestação de trabalho é inválido.");
    }

    private static void ValidarDatasVinculo(RegistoVinculoRequest req, DateOnly hoje)
    {
        if (req.DataNascimentoTrabalhador > hoje)
            throw new ValidationException("A data de nascimento do trabalhador não pode ser futura.");

        if (req.DataInicioContrato <= req.DataNascimentoTrabalhador)
            throw new ValidationException("A data de início do contrato deve ser posterior à data de nascimento do trabalhador.");
    }

    private static void ValidarPrazoVinculo(RegistoVinculoRequest req, DateOnly hoje)
    {
        if (req.DataInicioContrato >= hoje)
            return;

        var isExcecao24Horas = req.TrabalhoPorTurnos ||
                                req.Modalidade == ModalidadeContrato.MuitoCurtaDuracao;
        var dentroDas24h = req.DataInicioContrato == hoje.AddDays(-1);

        if (isExcecao24Horas && dentroDas24h)
            return;

        if (!string.IsNullOrWhiteSpace(req.JustificacaoForaPrazo))
            return;

        throw new ValidationException(
            "Comunicação fora de prazo legal. Para datas anteriores a hoje (exceto turnos/curta duração nas últimas 24h), " +
            "é obrigatório fornecer 'JustificacaoForaPrazo' e submeter comprovativo posteriormente.");
    }

    /// <summary>
    /// Valida os dados de uma comunicação de remuneração permanente.
    /// </summary>
    /// <param name="req">Pedido a validar.</param>
    /// <exception cref="ValidationException">Lançada quando o pedido contém dados inválidos.</exception>
    public static void ValidarRemuneracaoPermanente(RemuneracaoPermanenteRequest req)
    {
        ArgumentNullException.ThrowIfNull(req);

        List<string> erros = [];

        if (!IsNissValido(req.NissTrabalhador))
            erros.Add("NISS do trabalhador inválido.");

        if (req.ValorRemuneracaoBase <= 0)
            erros.Add("A remuneração base deve ser superior a zero.");

        if (req.ValorDiuturnidades < 0)
            erros.Add("As diuturnidades não podem ser negativas.");

        if (string.IsNullOrWhiteSpace(req.CodigoNaturezaRemuneracao))
            erros.Add("O código de natureza da remuneração é obrigatório.");

        if (erros.Count > 0)
            throw new ValidationException(string.Join(" ", erros));
    }

    /// <summary>
    /// Valida o ficheiro comprovativo (máximo 3 MB, PDF/PNG/JPG/JPEG e nome de ficheiro seguro).
    /// </summary>
    /// <param name="req">Pedido de upload a validar.</param>
    /// <exception cref="ValidationException">Lançada quando o ficheiro ou o seu nome não cumprem os requisitos da PSi.</exception>
    public static void ValidarFicheiroUpload(UploadComprovativoRequest req)
    {
        ArgumentNullException.ThrowIfNull(req);

        if (req.Conteudo is null || req.Conteudo.Length == 0)
            throw new ValidationException("O ficheiro está vazio.");

        if (req.Conteudo.Length > TamanhoMaximoBytes)
            throw new ValidationException("O ficheiro excede o limite máximo de 3 MB exigido pela PSi.");

        var nomeFicheiro = req.NomeFicheiro ?? string.Empty;
        var extensao = Path.GetExtension(nomeFicheiro).ToLowerInvariant();
        if (!ExtensoesPermitidas.Contains(extensao))
            throw new ValidationException($"Extensão '{extensao}' não permitida. Use PDF, PNG ou JPG.");

        if (nomeFicheiro.Length > TamanhoMaximoNomeFicheiro)
            throw new ValidationException("O nome do ficheiro não pode exceder 100 caracteres.");

        if (string.IsNullOrWhiteSpace(nomeFicheiro) || NomeFicheiroInvalido(nomeFicheiro))
            throw new ValidationException("O nome do ficheiro contém caminhos ou caracteres inválidos.");
    }

    private static bool NomeFicheiroInvalido(string nomeFicheiro)
        => nomeFicheiro.IndexOfAny(CaracteresInvalidosNomeFicheiro) >= 0 ||
           nomeFicheiro.Any(char.IsControl);
}
