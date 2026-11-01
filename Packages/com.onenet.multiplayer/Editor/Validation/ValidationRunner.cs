using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;

namespace OneNet.Editor
{
    public static class ValidationRunner
    {
        private static readonly ModuleLog Log = new ModuleLog("Setup");

        public static List<ValidationIssue> Run(OneNetSettings settings) => Run(settings, DiscoverRules());

        public static List<ValidationIssue> Run(OneNetSettings settings, IEnumerable<IValidationRule> rules)
        {
            var context = new ValidationContext(settings);
            var issues = new List<ValidationIssue>();

            foreach (var rule in rules)
            {
                try
                {
                    issues.AddRange(rule.Check(context));
                }
                catch (Exception e)
                {
                    issues.Add(new ValidationIssue("ON-SETUP-000", ValidationSeverity.Error,
                        $"Validation rule {rule.GetType().Name} failed: {e.Message}"));
                }
            }

            return issues.OrderByDescending(issue => issue.Severity).ToList();
        }

        public static int FixAllSafe(IEnumerable<ValidationIssue> issues)
        {
            int applied = 0;
            foreach (var issue in issues)
            {
                if (!issue.HasFix || !issue.IsSafeFix) continue;

                try
                {
                    issue.Fix();
                    applied++;
                }
                catch (Exception e)
                {
                    Log.Error($"Fix for {issue.Code} failed: {e}");
                }
            }
            return applied;
        }

        internal static IEnumerable<IValidationRule> DiscoverRules()
        {
            return TypeCache.GetTypesDerivedFrom<IValidationRule>()
                .Where(type => !type.IsAbstract && !type.IsInterface && type.GetConstructor(Type.EmptyTypes) != null)
                .OrderBy(type => type.FullName, StringComparer.Ordinal)
                .Select(type => (IValidationRule)Activator.CreateInstance(type));
        }
    }
}
