using System;

namespace OneNet
{

    public readonly struct OneNetError : IEquatable<OneNetError>
    {
        public string Code { get; }

        public string Message { get; }

        public string Hint { get; }

        public string Detail { get; }

        public OneNetError(string code, string message, string hint = null, string detail = null)
        {
            Code = code;
            Message = message;
            Hint = hint;
            Detail = detail;
        }

        public static OneNetError None => default;

        public bool IsNone => string.IsNullOrEmpty(Code);

        public OneNetError With(string detail) => new OneNetError(Code, Message, Hint, detail);

        public override string ToString()
        {
            if (IsNone) return "None";
            string text = $"{Code}: {Message}";
            if (!string.IsNullOrEmpty(Detail)) text += $" ({Detail})";
            if (!string.IsNullOrEmpty(Hint)) text += $" Fix: {Hint}";
            return text;
        }

        public bool Equals(OneNetError other) => string.Equals(Code, other.Code, StringComparison.Ordinal);
        public override bool Equals(object obj) => obj is OneNetError other && Equals(other);
        public override int GetHashCode() => Code == null ? 0 : StringComparer.Ordinal.GetHashCode(Code);
        public static bool operator ==(OneNetError a, OneNetError b) => a.Equals(b);
        public static bool operator !=(OneNetError a, OneNetError b) => !a.Equals(b);
    }
}