using System;
using Object = UnityEngine.Object;

namespace OneNet.Editor
{
    public sealed class ValidationIssue
    {
        public ValidationIssue(string code, ValidationSeverity severity, string message, Object context = null,
            string fixLabel = null, Action fix = null, bool isSafeFix = false)
        {
            Code = code;
            Severity = severity;
            Message = message;
            Context = context;
            FixLabel = fixLabel;
            Fix = fix;
            IsSafeFix = isSafeFix;
        }

        public string Code { get; }
        public ValidationSeverity Severity { get; }
        public string Message { get; }
        public Object Context { get; }
        public string FixLabel { get; }
        public Action Fix { get; }

        // Safe fixes only touch OneNet settings and can run without asking.
        public bool IsSafeFix { get; }

        public bool HasFix => Fix != null;

        public override string ToString() => $"{Severity} {Code}: {Message}";
    }
}
