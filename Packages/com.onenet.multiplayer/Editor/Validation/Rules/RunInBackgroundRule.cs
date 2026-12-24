using System.Collections.Generic;
using UnityEditor;

namespace OneNet.Editor
{
    internal sealed class RunInBackgroundRule : IValidationRule
    {
        public IEnumerable<ValidationIssue> Check(ValidationContext context)
        {
            if (PlayerSettings.runInBackground) yield break;

            yield return new ValidationIssue("ON-SETUP-701", ValidationSeverity.Warning,
                "Run In Background is off, so a game window stops sending and receiving while it is not focused.",
                null, "Enable Run In Background", () => PlayerSettings.runInBackground = true);
        }
    }
}
