using System.Globalization;
using System.Numerics;
using System.Text;
using System.Xml;
using System.Xml.Linq;

namespace ProcessamentoSalarial.Banca.Sepa;

/// <summary>
/// Gera o ficheiro bancário SEPA ISO 20022 XML (<c>pain.001.001.03</c>) para pagamento de salários.
/// </summary>
public static class SepaSalaryGenerator
{
    private static readonly XNamespace Namespace = "urn:iso:std:iso:20022:tech:xsd:pain.001.001.03";
    private const string PontuacaoPermitida = " -.,/()";

    /// <summary>
    /// Gera o documento SEPA <c>pain.001.001.03</c> para o lote de salários indicado.
    /// </summary>
    /// <param name="lote">Lote de pagamento com a empresa ordenante e as transferências.</param>
    /// <returns>Documento XML SEPA em UTF-8 sem BOM.</returns>
    /// <exception cref="ArgumentNullException">Lançada quando o lote ou a lista de transferências é nula.</exception>
    /// <exception cref="ArgumentException">Lançada quando existem transferências nulas, IBAN inválidos ou valores líquidos não positivos.</exception>
    public static string GerarXmlPain001(LotePagamentoSalarios lote)
    {
        ArgumentNullException.ThrowIfNull(lote);
        var transferencias = lote.Transferencias
            ?? throw new ArgumentNullException(nameof(lote), "A lista de transferências é obrigatória.");

        var ibanEmpresa = NormalizarIban(lote.IbanContaEmpresa);
        if (!IsIbanValido(ibanEmpresa))
            throw new ArgumentException($"IBAN da empresa inválido: {lote.IbanContaEmpresa}", nameof(lote));

        var ibansTrabalhadores = new List<string>(transferencias.Count);
        decimal somaTotal = 0m;

        foreach (var transferencia in transferencias)
        {
            if (transferencia is null)
                throw new ArgumentException("O lote contém uma transferência nula.", nameof(lote));

            if (transferencia.ValorLiquido <= 0m)
                throw new ArgumentException($"Valor líquido inválido para {transferencia.NomeTrabalhador}.", nameof(lote));

            var ibanTrabalhador = NormalizarIban(transferencia.IbanTrabalhador);
            if (!IsIbanValido(ibanTrabalhador))
            {
                throw new ArgumentException(
                    $"IBAN inválido para o trabalhador {transferencia.NomeTrabalhador}: {transferencia.IbanTrabalhador}",
                    nameof(lote));
            }

            ibansTrabalhadores.Add(ibanTrabalhador);
            somaTotal += transferencia.ValorLiquido;
        }

        var documento = CriarDocumento(lote, ibanEmpresa, transferencias, ibansTrabalhadores, somaTotal);
        return Serializar(documento);
    }

    /// <summary>Remove acentos e caracteres não suportados por alguns portais bancários portugueses.</summary>
    /// <param name="input">Texto original.</param>
    /// <param name="maxLength">Número máximo de caracteres a devolver.</param>
    /// <returns>Texto sanitizado e limitado a <paramref name="maxLength"/> caracteres.</returns>
    public static string SanitizarTexto(string input, int maxLength)
    {
        if (string.IsNullOrWhiteSpace(input))
            return string.Empty;

        var normalizado = input.Normalize(NormalizationForm.FormD);
        var construtor = new StringBuilder(normalizado.Length);

        foreach (char c in normalizado)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark)
                continue;

            if (EhCaracterPermitido(c))
                construtor.Append(c);
        }

        var resultado = construtor.ToString().Normalize(NormalizationForm.FormC).Trim();
        return resultado.Length > maxLength ? resultado[..maxLength] : resultado;
    }

    /// <summary>Remove espaços e normaliza o IBAN para maiúsculas.</summary>
    /// <param name="iban">IBAN original.</param>
    /// <returns>IBAN sem espaços e em maiúsculas.</returns>
    public static string NormalizarIban(string iban)
    {
        ArgumentNullException.ThrowIfNull(iban);
        return iban.Replace(" ", string.Empty).Trim().ToUpperInvariant();
    }

    /// <summary>Valida matematicamente um IBAN segundo a ISO 13616 (módulo 97).</summary>
    /// <param name="iban">IBAN a validar, com ou sem espaços.</param>
    /// <returns><see langword="true"/> se o IBAN for válido; caso contrário, <see langword="false"/>.</returns>
    public static bool IsIbanValido(string iban)
    {
        if (string.IsNullOrWhiteSpace(iban))
            return false;

        iban = NormalizarIban(iban);
        if (iban.Length < 15 || iban.Length > 34)
            return false;

        var rearranjado = iban[4..] + iban[..4];
        var construtor = new StringBuilder(rearranjado.Length + 10);

        foreach (char c in rearranjado)
        {
            if (char.IsAsciiDigit(c))
                construtor.Append(c);
            else if (char.IsAsciiLetterUpper(c))
                construtor.Append(c - 'A' + 10);
            else
                return false;
        }

        return BigInteger.Parse(construtor.ToString(), CultureInfo.InvariantCulture) % 97 == 1;
    }

    private static XDocument CriarDocumento(
        LotePagamentoSalarios lote,
        string ibanEmpresa,
        IReadOnlyList<TransferenciaTrabalhador> transferencias,
        IReadOnlyList<string> ibansTrabalhadores,
        decimal somaTotal)
    {
        var pmtInf = new XElement(Namespace + "PmtInf",
            new XElement(Namespace + "PmtInfId", SanitizarTexto($"{lote.IdMensagem}-PMT", 35)),
            new XElement(Namespace + "PmtMtd", "TRF"),
            new XElement(Namespace + "BtchBookg", lote.LoteUnicoNoExtrato ? "true" : "false"),
            new XElement(Namespace + "NbOfTxs", transferencias.Count.ToString(CultureInfo.InvariantCulture)),
            new XElement(Namespace + "CtrlSum", FormatarMontante(somaTotal)),
            new XElement(Namespace + "PmtTpInf",
                new XElement(Namespace + "SvcLvl",
                    new XElement(Namespace + "Cd", "SEPA")),
                new XElement(Namespace + "CtgyPurp",
                    new XElement(Namespace + "Cd", "SALA"))),
            new XElement(Namespace + "ReqdExctnDt",
                lote.DataExecucaoTransferencia.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)),
            new XElement(Namespace + "Dbtr",
                new XElement(Namespace + "Nm", SanitizarTexto(lote.NomeEmpresaOrdenante, 70))),
            new XElement(Namespace + "DbtrAcct",
                new XElement(Namespace + "Id",
                    new XElement(Namespace + "IBAN", ibanEmpresa)),
                new XElement(Namespace + "Ccy", "EUR")),
            new XElement(Namespace + "DbtrAgt",
                new XElement(Namespace + "FinInstnId",
                    new XElement(Namespace + "BIC", lote.BicBancoEmpresa.Trim().ToUpperInvariant()))),
            new XElement(Namespace + "ChrgBr", "SLEV"));

        for (var i = 0; i < transferencias.Count; i++)
            pmtInf.Add(CriarTransferencia(transferencias[i], ibansTrabalhadores[i]));

        return new XDocument(
            new XDeclaration("1.0", "UTF-8", null),
            new XElement(Namespace + "Document",
                new XElement(Namespace + "CstmrCdtTrfInitn",
                    new XElement(Namespace + "GrpHdr",
                        new XElement(Namespace + "MsgId", SanitizarTexto(lote.IdMensagem, 35)),
                        new XElement(Namespace + "CreDtTm",
                            DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture)),
                        new XElement(Namespace + "NbOfTxs",
                            transferencias.Count.ToString(CultureInfo.InvariantCulture)),
                        new XElement(Namespace + "CtrlSum", FormatarMontante(somaTotal)),
                        new XElement(Namespace + "InitgPty",
                            new XElement(Namespace + "Nm", SanitizarTexto(lote.NomeEmpresaOrdenante, 70)),
                            new XElement(Namespace + "Id",
                                new XElement(Namespace + "OrgId",
                                    new XElement(Namespace + "Othr",
                                        new XElement(Namespace + "Id", lote.NifEmpresaOrdenante)))))),
                    pmtInf)));
    }

    private static XElement CriarTransferencia(TransferenciaTrabalhador transferencia, string iban)
        => new(Namespace + "CdtTrfTxInf",
            new XElement(Namespace + "PmtId",
                new XElement(Namespace + "EndToEndId", SanitizarTexto(transferencia.ReferenciaPagamento, 35))),
            new XElement(Namespace + "Amt",
                new XElement(Namespace + "InstdAmt",
                    new XAttribute("Ccy", "EUR"),
                    FormatarMontante(transferencia.ValorLiquido))),
            new XElement(Namespace + "Cdtr",
                new XElement(Namespace + "Nm", SanitizarTexto(transferencia.NomeTrabalhador, 70))),
            new XElement(Namespace + "CdtrAcct",
                new XElement(Namespace + "Id",
                    new XElement(Namespace + "IBAN", iban))),
            new XElement(Namespace + "RmtInf",
                new XElement(Namespace + "Ustrd", SanitizarTexto(transferencia.DescritivoExtrato, 140))));

    private static string FormatarMontante(decimal valor)
        => valor.ToString("F2", CultureInfo.InvariantCulture);

    private static bool EhCaracterPermitido(char c)
        => char.IsAsciiLetterOrDigit(c) || PontuacaoPermitida.Contains(c, StringComparison.Ordinal);

    private static string Serializar(XDocument documento)
    {
        using var stream = new MemoryStream();
        var settings = new XmlWriterSettings
        {
            Encoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false),
            Indent = true
        };

        using (var writer = XmlWriter.Create(stream, settings))
            documento.Save(writer);

        return Encoding.UTF8.GetString(stream.ToArray());
    }
}
