using System.Collections.Generic;

namespace OneNet.Editor
{
    // Implementations with a public parameterless constructor are discovered automatically.
    public interface IValidationRule
    {
        IEnumerable<ValidationIssue> Check(ValidationContext context);
    }
}
