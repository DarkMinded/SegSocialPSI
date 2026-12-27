namespace ProcessamentoSalarial.Banca.Sepa;

/// <summary>
/// Lote de pagamento de salários a enviar ao banco no formato SEPA <c>pain.001.001.03</c>.
/// </summary>
public sealed record LotePagamentoSalarios
{
    /// <summary>Identificador único da mensagem SEPA (por exemplo, <c>SAL-202612-001</c>).</summary>
    public required string IdMensagem { get; init; }

    /// <summary>Nome da empresa ordenante.</summary>
    public required string NomeEmpresaOrdenante { get; init; }

    /// <summary>NIF da empresa ordenante.</summary>
    public required string NifEmpresaOrdenante { get; init; }

    /// <summary>IBAN da conta da empresa ordenante, com ou sem espaços.</summary>
    public required string IbanContaEmpresa { get; init; }

    /// <summary>BIC do banco da empresa ordenante.</summary>
    public required string BicBancoEmpresa { get; init; }

    /// <summary>Data de execução das transferências.</summary>
    public required DateOnly DataExecucaoTransferencia { get; init; }

    /// <summary>
    /// <see langword="true"/> gera um débito único global no extrato da empresa
    /// (confidencialidade salarial); <see langword="false"/> apresenta cada transferência.
    /// </summary>
    public bool LoteUnicoNoExtrato { get; init; } = true;

    /// <summary>Transferências individuais dos trabalhadores.</summary>
    public required IReadOnlyList<TransferenciaTrabalhador> Transferencias { get; init; }
}

/// <summary>
/// Transferência individual do salário líquido de um trabalhador.
/// </summary>
public sealed record TransferenciaTrabalhador
{
    /// <summary>Referência única de pagamento (<c>EndToEndId</c>).</summary>
    public required string ReferenciaPagamento { get; init; }

    /// <summary>Nome do trabalhador beneficiário.</summary>
    public required string NomeTrabalhador { get; init; }

    /// <summary>IBAN do trabalhador, com ou sem espaços.</summary>
    public required string IbanTrabalhador { get; init; }

    /// <summary>Valor líquido a transferir, em euros.</summary>
    public required decimal ValorLiquido { get; init; }

    /// <summary>Descritivo apresentado no extrato do trabalhador.</summary>
    public required string DescritivoExtrato { get; init; }
}
