using Microsoft.Extensions.Options;
using SegurancaSocial.PSi.Client.Domain;

namespace SegurancaSocial.PSi.Client.Configuration;

/// <summary>
/// Valida <see cref="PSiOptions"/> quando estes são resolvidos pelo contentor de DI.
/// </summary>
internal sealed class PSiOptionsValidator : IValidateOptions<PSiOptions>
{
    public ValidateOptionsResult Validate(string? name, PSiOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        List<string> falhas = [];

        if (!PSiLegalValidator.IsNissValido(options.NissEntidadeEmpregadora))
        {
            falhas.Add(
                $"{nameof(PSiOptions.NissEntidadeEmpregadora)} deve ser um NISS válido de 11 dígitos.");
        }

        if (string.IsNullOrWhiteSpace(options.PasswordOuToken))
            falhas.Add($"{nameof(PSiOptions.PasswordOuToken)} é obrigatório.");

        if (!Enum.IsDefined(options.Ambiente))
            falhas.Add($"{nameof(PSiOptions.Ambiente)} tem um valor inválido.");

        return falhas.Count == 0
            ? ValidateOptionsResult.Success
            : ValidateOptionsResult.Fail(falhas);
    }
}
