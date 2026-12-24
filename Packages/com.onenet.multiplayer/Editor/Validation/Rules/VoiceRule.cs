using System;
using System.Collections.Generic;

namespace OneNet.Editor
{
    internal sealed class VoiceRule : IValidationRule
    {
        private readonly Func<bool> _hasVoiceBackend;

        public VoiceRule() : this(() => VoiceBackendRegistry.HasAvailable)
        {
        }

        internal VoiceRule(Func<bool> hasVoiceBackend)
        {
            _hasVoiceBackend = hasVoiceBackend;
        }

        public IEnumerable<ValidationIssue> Check(ValidationContext context)
        {
            var settings = context.Settings;
            if (!settings.Voice.Enabled || _hasVoiceBackend()) yield break;

            yield return new ValidationIssue("ON-SETUP-901", ValidationSeverity.Warning,
                "Voice is enabled but no voice backend is installed. Install Photon Voice from the Fusion Hub (Addons > Voice), or turn Voice off.",
                settings, "Turn Voice off", () => SettingsEditing.Modify(settings, "Turn Voice Off", s => s.voice.enabled = false));
        }
    }
}
