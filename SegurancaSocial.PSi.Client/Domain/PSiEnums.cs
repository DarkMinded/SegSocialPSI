namespace SegurancaSocial.PSi.Client.Domain;

/// <summary>
/// Modalidade do contrato de trabalho a comunicar à PSi.
/// </summary>
public enum ModalidadeContrato
{
    /// <summary>Contrato de trabalho sem termo.</summary>
    SemTermo = 1,

    /// <summary>Contrato de trabalho a termo certo.</summary>
    TermoCerto = 2,

    /// <summary>Contrato de trabalho a termo incerto.</summary>
    TermoIncerto = 3,

    /// <summary>Contrato de trabalho de muito curta duração.</summary>
    MuitoCurtaDuracao = 4
}

/// <summary>
/// Local ou forma de prestação do trabalho.
/// </summary>
public enum TipoPrestacaoTrabalho
{
    /// <summary>Trabalho presencial nas instalações da entidade empregadora.</summary>
    Presencial = 1,

    /// <summary>Trabalho prestado em regime de teletrabalho.</summary>
    Teletrabalho = 2,

    /// <summary>Regime alternado entre trabalho presencial e teletrabalho.</summary>
    Alternado = 3
}
