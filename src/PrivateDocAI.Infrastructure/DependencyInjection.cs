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

        services.AddSingleton<IFileStorage, LocalFileStorage>();

        return services;
    }
}
