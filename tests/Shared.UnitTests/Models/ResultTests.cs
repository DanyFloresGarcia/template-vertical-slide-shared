using FluentAssertions;
using Shared.Abstractions.Models;

namespace Shared.UnitTests.Models;

public class ResultTests
{
    // CT-RR-U01: Result.Success construye con IsSuccess=true, ErrorKind=None
    [Fact]
    public void CT_RR_U01_Success_SetsIsSuccessTrue_AndErrorKindNone()
    {
        var result = Result<int>.Success(42);

        result.IsSuccess.Should().BeTrue();
        result.IsFailure.Should().BeFalse();
        result.Data.Should().Be(42);
        result.ErrorKind.Should().Be(ErrorKind.None);
        result.Error.Should().BeNull();
    }

    // CT-RR-U02: Result.Failure default ErrorKind = Unknown
    [Fact]
    public void CT_RR_U02_Failure_DefaultErrorKind_IsUnknown()
    {
        var result = Result<int>.Failure("oops");

        result.IsFailure.Should().BeTrue();
        result.IsSuccess.Should().BeFalse();
        result.ErrorKind.Should().Be(ErrorKind.Unknown);
        result.Error.Should().Be("oops");
    }

    // CT-RR-U03: Result.Failure con ErrorKind explícito
    [Fact]
    public void CT_RR_U03_Failure_WithExplicitErrorKind_Upstream()
    {
        var result = Result<int>.Failure("upstream caido", ErrorKind.Upstream);

        result.ErrorKind.Should().Be(ErrorKind.Upstream);
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be("upstream caido");
    }

    // CT-RR-U04: Result no-genérico mismo comportamiento
    [Fact]
    public void CT_RR_U04_NonGenericResult_Failure_WithValidationKind()
    {
        var result = Result.Failure("validation fail", ErrorKind.Validation);

        result.ErrorKind.Should().Be(ErrorKind.Validation);
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be("validation fail");
        result.IsSuccess.Should().BeFalse();
    }

    [Fact]
    public void NonGenericResult_Success_SetsIsSuccessTrue()
    {
        var result = Result.Success();

        result.IsSuccess.Should().BeTrue();
        result.IsFailure.Should().BeFalse();
        result.ErrorKind.Should().Be(ErrorKind.None);
        result.Error.Should().BeNull();
    }

    [Fact]
    public void Failure_WithNotFoundKind_SetsCorrectKind()
    {
        var result = Result<string>.Failure("invitado no existe", ErrorKind.NotFound);

        result.ErrorKind.Should().Be(ErrorKind.NotFound);
        result.IsFailure.Should().BeTrue();
    }

    [Fact]
    public void Failure_WithCancelledKind_SetsCorrectKind()
    {
        var result = Result<string>.Failure("request cancelled", ErrorKind.Cancelled);

        result.ErrorKind.Should().Be(ErrorKind.Cancelled);
    }

    [Fact]
    public void Success_DataIsNull_WhenNullableRefTypePassed()
    {
        var result = Result<string?>.Success(null);

        result.IsSuccess.Should().BeTrue();
        result.Data.Should().BeNull();
        result.ErrorKind.Should().Be(ErrorKind.None);
    }
}
