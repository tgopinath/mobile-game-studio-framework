using System;

namespace Studio.Core
{
    /// <summary>A failure with a stable, machine-readable code and a human-readable message.</summary>
    public readonly struct Error
    {
        public readonly string Code;
        public readonly string Message;

        public Error(string code, string message)
        {
            Code = code ?? throw new ArgumentNullException(nameof(code));
            Message = message ?? string.Empty;
        }

        public override string ToString() => $"{Code}: {Message}";
    }

    /// <summary>Outcome of an operation that can fail for expected reasons (no exceptions for control flow).</summary>
    public readonly struct Result
    {
        public readonly bool IsSuccess;
        public readonly Error Error;

        private Result(bool ok, Error error) { IsSuccess = ok; Error = error; }

        public static Result Ok() => new Result(true, default);
        public static Result Fail(string code, string message) => new Result(false, new Error(code, message));
        public static Result Fail(Error error) => new Result(false, error);

        public override string ToString() => IsSuccess ? "Ok" : $"Fail({Error})";
    }

    public readonly struct Result<T>
    {
        public readonly bool IsSuccess;
        public readonly T Value;
        public readonly Error Error;

        private Result(bool ok, T value, Error error) { IsSuccess = ok; Value = value; Error = error; }

        public static Result<T> Ok(T value) => new Result<T>(true, value, default);
        public static Result<T> Fail(string code, string message) => new Result<T>(false, default, new Error(code, message));
        public static Result<T> Fail(Error error) => new Result<T>(false, default, error);

        public override string ToString() => IsSuccess ? $"Ok({Value})" : $"Fail({Error})";
    }
}
