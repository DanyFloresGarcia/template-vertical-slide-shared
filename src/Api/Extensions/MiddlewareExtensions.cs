namespace Api.Extensions;

public static class MiddlewareExtensions
{
    public static IApplicationBuilder UseSecurityHeaders(this IApplicationBuilder app)
    {
        return app.UseMiddleware<Api.Middlewares.SecurityHeadersMiddleware>();
    }

    public static IApplicationBuilder UseCorrelation(this IApplicationBuilder app)
    {
        return app.UseMiddleware<Api.Middlewares.CorrelationMiddleware>();
    }
}