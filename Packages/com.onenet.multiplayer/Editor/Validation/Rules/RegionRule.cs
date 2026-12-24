using System;
using System.Collections.Generic;
using System.Linq;

namespace OneNet.Editor
{
    internal sealed class RegionRule : IValidationRule
    {
        private readonly Func<bool> _hasOnlineBackend;

        public RegionRule() : this(() => BackendRegistry.All.Any(factory => factory.IsAvailable && factory.Priority > 0))
        {
        }

        internal RegionRule(Func<bool> hasOnlineBackend)
        {
            _hasOnlineBackend = hasOnlineBackend;
        }

        public IEnumerable<ValidationIssue> Check(ValidationContext context)
        {
            var settings = context.Settings;
            bool isAuto = string.Equals(settings.Session.Region, SessionOptions.AutoRegion, StringComparison.OrdinalIgnoreCase);
            if (!isAuto || !_hasOnlineBackend()) yield break;

            yield return new ValidationIssue("ON-SETUP-801", ValidationSeverity.Info,
                "Region is 'auto', so two players (even on the same machine) can land in different regions and never meet. " +
                "Set a fixed region for testing, for example 'in', 'asia', 'eu' or 'us'.",
                settings);
        }
    }
}
