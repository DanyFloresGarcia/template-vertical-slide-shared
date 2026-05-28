using Api.Common;
using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Shared.Abstractions.Models;
using System.Text.Json;

namespace WebSol.UnitTests.Common;

/// <summary>
/// RED tests for ApiResults.From helper.
/// ApiResults.cs does NOT exist yet — these tests will FAIL to compile until
/// src/Api/Common/ApiResults.cs is created.
/// </summary>
public class ApiResultsTests
{
    // CT-RR-A01: From(Success) → 200 con ApiResponse<T>
    [Fact]
    public void CT_RR_A01_From_SuccessResult_Returns200WithApiResponseBody()
    {
        var result = Result<List<int>>.Success([1, 2, 3]);

        var httpResult = ApiResults.From(result);

        httpResult.Should().NotBeNull();

        // Resolve the concrete Ok result and inspect body
        var okResult = httpResult.Should().BeOfType<Ok<ApiResponse<List<int>>>>().Subject;
        okResult.StatusCode.Should().Be(StatusCodes.Status200OK);
        okResult.Value.Should().NotBeNull();
        okResult.Value!.Data.Should().BeEquivalentTo(new[] { 1, 2, 3 });
        okResult.Value!.Success.Should().BeTrue();
    }

    // CT-RR-A02: From(Failure Validation) → 400
    [Fact]
    public void CT_RR_A02_From_ValidationFailure_Returns400WithErrorBody()
    {
        var result = Result<int>.Failure("idDetalle requerido", ErrorKind.Validation);

        var httpResult = ApiResults.From(result);

        var jsonResult = httpResult.Should().BeOfType<JsonHttpResult<ErrorResponse>>().Subject;
        jsonResult.StatusCode.Should().Be(StatusCodes.Status400BadRequest);
        jsonResult.Value!.Error.Should().Be("idDetalle requerido");
    }

    // CT-RR-A03: From(Failure Upstream) → 502 con mensaje genérico (CRITICAL — no-leak)
    [Fact]
    public void CT_RR_A03_From_UpstreamFailure_Returns502WithGenericMessage_NoLeak()
    {
        const string internalDetail = "HTTP 500 from https://ext-api.acity.com.pe/some/internal/path";
        var result = Result<int>.Failure(internalDetail, ErrorKind.Upstream);

        var httpResult = ApiResults.From(result);

        var jsonResult = httpResult.Should().BeOfType<JsonHttpResult<ErrorResponse>>().Subject;
        jsonResult.StatusCode.Should().Be(StatusCodes.Status502BadGateway);

        // CRITICAL: internal URL must NOT leak to client
        jsonResult.Value!.Error.Should().NotContain("ext-api.acity.com.pe");
        jsonResult.Value!.Error.Should().Contain("Servicio upstream no disponible");
    }

    // CT-RR-A04: From(Failure NotFound) → 404
    [Fact]
    public void CT_RR_A04_From_NotFoundFailure_Returns404()
    {
        var result = Result<int>.Failure("invitado X no existe", ErrorKind.NotFound);

        var httpResult = ApiResults.From(result);

        var jsonResult = httpResult.Should().BeOfType<JsonHttpResult<ErrorResponse>>().Subject;
        jsonResult.StatusCode.Should().Be(StatusCodes.Status404NotFound);
    }

    // CT-RR-A05: From(Failure Unknown) → 500 mensaje genérico
    [Fact]
    public void CT_RR_A05_From_UnknownFailure_Returns500WithGenericMessage()
    {
        var result = Result<int>.Failure("anything"); // default ErrorKind.Unknown

        var httpResult = ApiResults.From(result);

        var jsonResult = httpResult.Should().BeOfType<JsonHttpResult<ErrorResponse>>().Subject;
        jsonResult.StatusCode.Should().Be(StatusCodes.Status500InternalServerError);
        jsonResult.Value!.Error.Should().Be("Error interno");
    }

    // Extra: From(Failure Cancelled) → 499
    [Fact]
    public void From_CancelledFailure_Returns499()
    {
        var result = Result<int>.Failure("request cancelled", ErrorKind.Cancelled);

        var httpResult = ApiResults.From(result);

        var jsonResult = httpResult.Should().BeOfType<JsonHttpResult<ErrorResponse>>().Subject;
        jsonResult.StatusCode.Should().Be(499);
        jsonResult.Value!.Error.Should().Be("Solicitud cancelada");
    }
}
