using System.Collections.Generic;

namespace OneNet.Editor
{
    internal sealed class DiagnosticsRule : IValidationRule
    {
        public IEnumerable<ValidationIssue> Check(ValidationContext context)
        {
            var settings = context.Settings;
            if (!settings.Diagnostics.Simulate) yield break;

            yield return new ValidationIssue("ON-SETUP-601", ValidationSeverity.Warning,
                "Network simulation is on, so every message is delayed in the editor and development builds. " +
                "Turn it off when you are done testing.",
                settings, "Turn off simulation",
                () => SettingsEditing.Modify(settings, "Disable Network Simulation", s => s.diagnostics.simulate = false),
                true);
        }
    }
}
