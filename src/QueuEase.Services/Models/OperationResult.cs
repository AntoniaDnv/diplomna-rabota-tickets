namespace QueuEase.Services.Models;

// What a service method returns when it can fail for a reason the user should see
// ("this service does not exist", "please try again"). Programming errors are still exceptions.
public class OperationResult<T>
{
    public bool Succeeded { get; private init; }

    public T? Value { get; private init; }

    public string? Error { get; private init; }

    public static OperationResult<T> Success(T value) => new() { Succeeded = true, Value = value };

    public static OperationResult<T> Failure(string error) => new() { Succeeded = false, Error = error };
}
