namespace Shared.Abstractions.Models;

public enum ErrorKind
{
    None = 0,
    Validation = 1,
    NotFound = 2,
    Upstream = 3,
    Cancelled = 4,
    Unknown = 99
}

public interface IResultInfo
{
    bool IsSuccess { get; }
    bool IsFailure { get; }
    string? Error { get; }
    ErrorKind ErrorKind { get; }
}

public record Result(bool IsSuccess, string? Error = null, ErrorKind ErrorKind = ErrorKind.None) : IResultInfo
{
    public bool IsFailure => !IsSuccess;

    public static Result Success() => new(true);
    public static Result Failure(string error, ErrorKind kind = ErrorKind.Unknown) => new(false, error, kind);
}

public record Result<T>(bool IsSuccess, T? Data = default, string? Error = null, ErrorKind ErrorKind = ErrorKind.None) : IResultInfo
{
    public bool IsFailure => !IsSuccess;

    public static Result<T> Success(T data) => new(true, data);
    public static Result<T> Failure(string error, ErrorKind kind = ErrorKind.Unknown) => new(false, default, error, kind);
}
