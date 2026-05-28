using Polly;
using Domain.Entities.GuestPortfolio;
using Infrastructure.Repositories;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Shared.Abstractions.Interfaces;
using WebSol.Features.Abstractions;
using WebSol.Features.GetEtiquetasInvitado;
using WebSol.Features.GetPuntosInvitado;
using WebSol.Features.IngestData;
using WebSol.Infrastructure.Database;
using WebSol.Infrastructure.External.EtiquetasPromociones;
using WebSol.Infrastructure.External.PuntosInvitado;
using WebSol.Pipelines;

namespace WebSol;

public static class DependencyInjection
{
    public static IServiceCollection AddWebSolModule(this IServiceCollection services, IConfiguration config, bool isWorker = false)
    {
        services.Configure<WebSolDatabaseOptions>(config.GetSection(WebSolDatabaseOptions.SectionName));
        services.AddScoped<IWebSolConnectionFactory, WebSolConnectionFactory>();

        // Core (SIEMPRE)
        services.AddScoped(typeof(IHandler<,>), typeof(LoggingPipelineDecorator<,>));

        if (isWorker)
        {
            services.AddScoped<IngestDataHandler>();
            services.AddScoped<IGuestPortfolioRepository, GuestPortfolioSqlRepository>();
            services.AddScoped<IGuestPortfolioExternal, GuestPortfolioFirestoreRepository>();
        }
        else
        {
            // API handlers
            services.AddScoped<Infrastructure.Repositories.LoteriaAcumulacionRepository>();
            services.AddScoped<Infrastructure.Repositories.SorteoAcumulacionRepository>();
            services.AddScoped<Infrastructure.Repositories.PromocionResultadoRepository>();
            services.AddScoped<Infrastructure.Repositories.EjecutivoCarteraRepository>();
            services.AddScoped<Features.GetLoteriaAcumulacion.GetLoteriaAcumulacionHandler>();
            services.AddScoped<Features.GetSorteoAcumulacion.GetSorteoAcumulacionHandler>();
            services.AddScoped<Features.GetPromocionResultado.GetPromocionResultadoHandler>();
            services.AddScoped<Features.ListarEjecutivosCartera.ListarEjecutivosCarteraHandler>();

            var enableEtiquetas = config.GetValue<bool>("Features:EnableEtiquetasInvitado", defaultValue: false);
            var enablePuntos = config.GetValue<bool>("Features:EnablePuntosInvitado", defaultValue: false);

            if (enableEtiquetas)
            {
                var etiquetasBaseUrl = config[$"{EtiquetasPromocionesOptions.SectionName}:BaseUrl"];
                var etiquetasApiKey = config[$"{EtiquetasPromocionesOptions.SectionName}:ApiKey"];
                if (string.IsNullOrWhiteSpace(etiquetasBaseUrl))
                    throw new InvalidOperationException("EtiquetasPromociones:BaseUrl is required.");
                if (string.IsNullOrWhiteSpace(etiquetasApiKey))
                    throw new InvalidOperationException(
                        "EtiquetasPromociones:ApiKey is required (use user-secrets in dev, Secrets Manager in prod).");

                var etiquetasTimeout = int.TryParse(config[$"{EtiquetasPromocionesOptions.SectionName}:TimeoutSeconds"], out var et) ? et : 5;
                var etiquetasRetry = int.TryParse(config[$"{EtiquetasPromocionesOptions.SectionName}:RetryCount"], out var er) ? er : 1;
                services.Configure<EtiquetasPromocionesOptions>(config.GetSection(EtiquetasPromocionesOptions.SectionName));
                services.AddHttpClient<IEtiquetasPromocionesClient, EtiquetasPromocionesClient>()
                    .AddStandardResilienceHandler(opts =>
                    {
                        opts.AttemptTimeout.Timeout = TimeSpan.FromSeconds(etiquetasTimeout);
                        opts.Retry.MaxRetryAttempts = etiquetasRetry;
                    });
                services.AddScoped<GetEtiquetasInvitadoHandler>();
            }

            if (enablePuntos)
            {
                var puntosBaseUrl = config[$"{PuntosInvitadoOptions.SectionName}:BaseUrl"];
                var puntosApiKey = config[$"{PuntosInvitadoOptions.SectionName}:ApiKey"];
                if (string.IsNullOrWhiteSpace(puntosBaseUrl))
                    throw new InvalidOperationException("PuntosInvitado:BaseUrl is required.");
                if (string.IsNullOrWhiteSpace(puntosApiKey))
                    throw new InvalidOperationException(
                        "PuntosInvitado:ApiKey is required (use user-secrets in dev, Secrets Manager in prod).");

                var puntosTimeout = int.TryParse(config[$"{PuntosInvitadoOptions.SectionName}:TimeoutSeconds"], out var ts) ? ts : 5;
                services.Configure<PuntosInvitadoOptions>(config.GetSection(PuntosInvitadoOptions.SectionName));
                services.AddHttpClient<IPuntosInvitadoClient, PuntosInvitadoClient>()
                    .AddResilienceHandler("puntos-timeout", builder =>
                    {
                        builder.AddTimeout(TimeSpan.FromSeconds(puntosTimeout));
                    });
                services.AddScoped<GetPuntosInvitadoHandler>();
            }
        }

        return services;
    }
}
