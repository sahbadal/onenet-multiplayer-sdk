namespace OneNet
{

    public readonly struct Result
    {
        public bool IsSuccess { get; }
        public bool IsFailure => !IsSuccess;

        public OneNetError Error { get; }

        private Result(bool isSuccess, OneNetError error)
        {
            IsSuccess = isSuccess;
            Error = error;
        }

        public static Result Ok() => new Result(true, OneNetError.None);

        public static Result Fail(OneNetError error) =>
            new Result(false, error.IsNone ? OneNetErrors.Core.Unknown : error);

        public static implicit operator Result(OneNetError error) => Fail(error);

        public override string ToString() => IsSuccess ? "Ok" : $"Fail({Error})";
    }

    public readonly struct Result<T>
    {
        public bool IsSuccess { get; }
        public bool IsFailure => !IsSuccess;

        public T Value { get; }

        public OneNetError Error { get; }

        private Result(bool isSuccess, T value, OneNetError error)
        {
            IsSuccess = isSuccess;
            Value = value;
            Error = error;
        }

        public static Result<T> Ok(T value) => new Result<T>(true, value, OneNetError.None);

        public static Result<T> Fail(OneNetError error) =>
            new Result<T>(false, default, error.IsNone ? OneNetErrors.Core.Unknown : error);

        public bool TryGetValue(out T value)
        {
            value = Value;
            return IsSuccess;
        }

        public static implicit operator Result<T>(OneNetError error) => Fail(error);

        public static implicit operator Result(Result<T> result) =>
            result.IsSuccess ? Result.Ok() : Result.Fail(result.Error);

        public override string ToString() => IsSuccess ? $"Ok({Value})" : $"Fail({Error})";
    }
}