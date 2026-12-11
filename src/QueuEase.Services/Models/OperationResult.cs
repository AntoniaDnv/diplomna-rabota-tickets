namespace QueuEase.Services.Models;

// What a service method returns when it can fail for a reason the user should see
// ("this service does not exist", "please try again"). Programming errors are still exceptions.
public class OperationResult
{
    public bool Succeeded { get; protected init; }

    public string? Error { get; protected init; }

    public static OperationResult Success() => new() { Succeeded = true };

    public static OperationResult Failure(string error) => new() { Succeeded = false, Error = error };
}

// The same, with a value when it succeeds.
public class OperationResult<T> : OperationResult
{
    public T? Value { get; private init; }

    public static OperationResult<T> Success(T value) => new() { Succeeded = true, Value = value };

    public static new OperationResult<T> Failure(string error) => new() { Succeeded = false, Error = error };
}
