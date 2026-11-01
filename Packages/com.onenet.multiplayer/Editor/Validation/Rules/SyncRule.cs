using System.Collections.Generic;

namespace OneNet.Editor
{
    internal sealed class SyncRule : IValidationRule
    {
        public IEnumerable<ValidationIssue> Check(ValidationContext context)
        {
            var settings = context.Settings;
            float minimum = 2f / settings.Sync.SendRate;

            if (settings.Sync.InterpolationDelay < minimum - 0.0001f)
            {
                yield return new ValidationIssue("ON-SETUP-401", ValidationSeverity.Info,
                    $"Interpolation delay ({settings.Sync.InterpolationDelay:0.###}s) is shorter than two send intervals " +
                    $"({minimum:0.###}s), so remote movement may stutter.",
                    settings, $"Set to {minimum:0.###}s",
                    () => SettingsEditing.Modify(settings, "Fix Interpolation Delay", s => s.sync.interpolationDelay = minimum),
                    true);
            }
        }
    }
}
