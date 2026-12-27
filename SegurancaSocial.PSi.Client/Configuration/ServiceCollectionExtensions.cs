using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using SegurancaSocial.PSi.Client.Configuration;
using SegurancaSocial.PSi.Client.Services;

namespace SegurancaSocial.PSi.Client.Configuration;

/// <summary>
/// Registo dos serviços do cliente PSi no contentor de injeção de dependências.
/// </summary>
public static class ServiceCollectionExtensions
{
    /// <summary>
    /// Regista as opções, o cliente HTTP REST autenticado com resiliência e os clientes PSi.
    /// </summary>
    /// <param name="services">Coleção de serviços.</param>
    /// <param name="configure">Configuração das opções PSi.</param>
    /// <returns>A própria coleção de serviços, para encadeamento.</returns>
    /// <exception cref="ArgumentNullException">Lançada quando <paramref name="services"/> ou <paramref name="configure"/> é nulo.</exception>
    public static IServiceCollection AddSegurancaSocialPSi(
        this IServiceCollection services,
        Action<PSiOptions> configure)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configure);

        services.AddOptions<PSiOptions>()
            .Configure(configure)
            .ValidateOnStart();
        services.TryAddEnumerable(
            ServiceDescriptor.Singleton<IValidateOptions<PSiOptions>, PSiOptionsValidator>());
        services.TryAddSingleton(TimeProvider.System);

        services.AddTransient<PSiAuthAndMaintenanceHandler>();

        services.AddHttpClient(PSiHttpClientNames.Rest, (sp, client) =>
        {
            var options = sp.GetRequiredService<IOptions<PSiOptions>>().Value;
            client.BaseAddress = new Uri(options.BaseUrlRest);
        })
        .AddHttpMessageHandler<PSiAuthAndMaintenanceHandler>()
        .AddStandardResilienceHandler();

        services.AddScoped<IVinculosClient, VinculosClient>();
        services.AddScoped<IRemuneracoesClient, RemuneracoesClient>();
        services.AddScoped<IObrigacoesClient, ObrigacoesClient>();

        return services;
    }
}
