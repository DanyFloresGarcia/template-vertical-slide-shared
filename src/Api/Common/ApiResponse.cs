namespace Api.Common;

public record ApiResponse<T>(T Data, bool Success = true, string? Message = null);