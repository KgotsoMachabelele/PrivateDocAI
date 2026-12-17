using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using PrivateDocAI.Application;
using PrivateDocAI.Infrastructure.Ollama;
using PrivateDocAI.Infrastructure.Persistence;
using PrivateDocAI.Infrastructure.Storage;

namespace PrivateDocAI.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration config)
    {
        services.AddDbContext<AppDbContext>(o =>
            o.UseSqlServer(config.GetConnectionString("Default")));

        services.Configure<OllamaOptions>(config.GetSection("Ollama"));

        services.AddHttpClient<OllamaClient>((sp, http) =>
        {
            var opt = sp.GetRequiredService<IOptions<OllamaOptions>>().Value;
            http.BaseAddress = new Uri(opt.BaseUrl);
            http.Timeout = TimeSpan.FromSeconds(opt.TimeoutSeconds);
        });
        services.AddTransient<ILlmClient>(sp => sp.GetRequiredService<OllamaClient>());
        services.AddTransient<IEmbeddingClient>(sp => sp.GetRequiredService<OllamaClient>());

        // Storage:Provider picks where uploads go: "Local" (default, Storage:RootPath) or "R2".
        var provider = config["Storage:Provider"] ?? "Local";
        if (provider.Equals("R2", StringComparison.OrdinalIgnoreCase))
        {
            // The app refuses to start if the R2 settings are missing.
            services.AddOptions<R2Options>()
                .Bind(config.GetSection("R2"))
                .ValidateDataAnnotations()
                .ValidateOnStart();
            services.AddSingleton<IFileStorage, R2FileStorage>();
        }
        else if (provider.Equals("Local", StringComparison.OrdinalIgnoreCase))
        {
            services.AddSingleton<IFileStorage, LocalFileStorage>();
        }
        else
        {
            throw new InvalidOperationException($"Unknown Storage:Provider '{provider}'. Use 'Local' or 'R2'.");
        }

        return services;
    }
}
