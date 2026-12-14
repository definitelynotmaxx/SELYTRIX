using Microsoft.Extensions.DependencyInjection;
using Selytrix.Connectors.Node64;

namespace Selytrix.Connectors;

public static class ServiceCollectionExtensions
{
    /// <summary>Registers the Node64 connector stack. The connector instance is updated at runtime via UpdateOptions.</summary>
    public static IServiceCollection AddSelytrixConnectors(this IServiceCollection services)
    {
        services.AddHttpClient();
        services.AddLogging();
        services.AddSingleton<Node64ClientOptions>();
        services.AddSingleton<INode64Connector, Node64Connector>();
        // The per-module connectors come from the facade instance (they share one transport).
        services.AddTransient(sp => sp.GetRequiredService<INode64Connector>().Healthchecks);
        services.AddTransient(sp => sp.GetRequiredService<INode64Connector>().Monitor64);
        return services;
    }
}
