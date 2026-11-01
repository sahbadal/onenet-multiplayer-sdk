using System;
using System.Collections.Generic;
using System.Linq;

namespace OneNet.Editor
{
    internal sealed class BackendRule : IValidationRule
    {
        public IEnumerable<ValidationIssue> Check(ValidationContext context)
        {
            var settings = context.Settings;
            string selected = settings.General.BackendId;
            bool isAuto = string.Equals(selected, GeneralOptions.AutoBackend, StringComparison.OrdinalIgnoreCase);

            if (!isAuto && !BackendRegistry.TryGet(selected, out _))
            {
                yield return new ValidationIssue("ON-SETUP-101", ValidationSeverity.Error,
                    $"The selected backend '{selected}' is not installed.", settings,
                    "Use Auto", () => SettingsEditing.SetBackend(settings, GeneralOptions.AutoBackend), true);
            }

            var factories = BackendRegistry.All.ToList();
            foreach (var factory in factories.Where(factory => !factory.IsAvailable))
            {
                yield return new ValidationIssue("ON-SETUP-102", ValidationSeverity.Warning,
                    $"{factory.DisplayName} is installed but not configured (for example a missing App ID).");
            }

            bool onlyOffline = factories.Where(factory => factory.IsAvailable).All(factory => factory.Priority <= 0);
            if (onlyOffline)
            {
                yield return new ValidationIssue("ON-SETUP-103", ValidationSeverity.Info,
                    "Only the offline Local backend is available. Install a backend such as Photon Fusion 2 to play online.");
            }
        }
    }
}
