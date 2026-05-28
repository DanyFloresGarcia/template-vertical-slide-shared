namespace WebSol.Infrastructure.External;

public sealed class UpstreamResponseException(string message) : Exception(message);
