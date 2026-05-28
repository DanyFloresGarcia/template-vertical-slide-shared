namespace Api.Common;

public record ErrorResponse(string Error, string? Detail = null);