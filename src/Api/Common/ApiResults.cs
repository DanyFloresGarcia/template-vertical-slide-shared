using Microsoft.AspNetCore.Http;
using Shared.Abstractions.Models;

namespace Api.Common;

public static class ApiResults
{
    public static IResult From<T>(Result<T> result)
    {
        if (result.IsSuccess)
            return Results.Ok(new ApiResponse<T>(result.Data!));

        var (status, message) = MapError(result.ErrorKind, result.Error);
        return Results.Json(new ErrorResponse(message), statusCode: status);
    }

    private static (int Status, string Message) MapError(ErrorKind kind, string? error) => kind switch
    {
        ErrorKind.Validation => (StatusCodes.Status400BadRequest,    error ?? "Solicitud invalida"),
        ErrorKind.NotFound   => (StatusCodes.Status404NotFound,      error ?? "Recurso no encontrado"),
        ErrorKind.Upstream   => (StatusCodes.Status502BadGateway,    "Servicio upstream no disponible"),
        ErrorKind.Cancelled  => (499,                                 "Solicitud cancelada"),
        _                    => (StatusCodes.Status500InternalServerError, "Error interno")
    };
}
