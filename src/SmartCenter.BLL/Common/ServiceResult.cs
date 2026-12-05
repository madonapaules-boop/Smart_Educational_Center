namespace SmartCenter.BLL.Common;

public enum FailureKind
{
    None = 0,
    Validation = 1,
    NotFound = 2,
    Forbidden = 3,
    Conflict = 4
}

public class ServiceResult
{
    public bool Succeeded { get; protected init; }
    public FailureKind FailureKind { get; protected init; }
    public string? ErrorMessage { get; protected init; }

    public static ServiceResult Success() => new() { Succeeded = true, FailureKind = FailureKind.None };

    public static ServiceResult Fail(FailureKind kind, string message) =>
        new() { Succeeded = false, FailureKind = kind, ErrorMessage = message };

    public static ServiceResult Validation(string message) => Fail(FailureKind.Validation, message);
    public static ServiceResult NotFound(string message = "Record not found.") => Fail(FailureKind.NotFound, message);
    public static ServiceResult Forbidden(string message = "Access denied.") => Fail(FailureKind.Forbidden, message);
    public static ServiceResult Conflict(string message = "The record was modified by another user. Please reload.") => Fail(FailureKind.Conflict, message);
}

public class ServiceResult<T> : ServiceResult
{
    public T? Data { get; private init; }

    public static ServiceResult<T> Success(T data) =>
        new() { Succeeded = true, FailureKind = FailureKind.None, Data = data };

    public new static ServiceResult<T> Fail(FailureKind kind, string message) =>
        new() { Succeeded = false, FailureKind = kind, ErrorMessage = message };

    public new static ServiceResult<T> Validation(string message) => Fail(FailureKind.Validation, message);
    public new static ServiceResult<T> NotFound(string message = "Record not found.") => Fail(FailureKind.NotFound, message);
    public new static ServiceResult<T> Forbidden(string message = "Access denied.") => Fail(FailureKind.Forbidden, message);
    public new static ServiceResult<T> Conflict(string message = "The record was modified by another user. Please reload.") => Fail(FailureKind.Conflict, message);
}
