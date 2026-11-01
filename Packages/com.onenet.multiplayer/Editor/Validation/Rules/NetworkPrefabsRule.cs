using System.Collections.Generic;
using System.Linq;
using UnityEditor;

namespace OneNet.Editor
{
    internal sealed class NetworkPrefabsRule : IValidationRule
    {
        public IEnumerable<ValidationIssue> Check(ValidationContext context)
        {
            var settings = context.Settings;
            var prefabs = settings.objects.prefabs;

            if (prefabs.Any(prefab => prefab == null))
            {
                yield return new ValidationIssue("ON-SETUP-301", ValidationSeverity.Info,
                    "The network prefab list has empty slots.", settings, "Remove empty slots",
                    () => SettingsEditing.Modify(settings, "Remove Empty Prefab Slots", s => s.objects.prefabs.RemoveAll(p => p == null)),
                    true);
            }

            var assigned = prefabs.Where(prefab => prefab != null).Distinct().ToList();

            foreach (var prefab in assigned)
            {
                if (!EditorUtility.IsPersistent(prefab))
                {
                    yield return new ValidationIssue("ON-SETUP-302", ValidationSeverity.Error,
                        $"'{prefab.name}' in the network prefab list is a scene object, not a prefab asset.", prefab);
                }
                else if (prefab.GetComponent<NetworkEntity>() == null)
                {
                    var target = prefab;
                    yield return new ValidationIssue("ON-SETUP-303", ValidationSeverity.Error,
                        $"Network prefab '{prefab.name}' has no NetworkEntity on its root.",
                        prefab, "Add NetworkEntity", () => PrefabEditing.AddComponent<NetworkEntity>(target));
                }
            }

            foreach (var group in assigned.GroupBy(prefab => prefab.name).Where(group => group.Count() > 1))
            {
                yield return new ValidationIssue("ON-SETUP-304", ValidationSeverity.Error,
                    $"Several network prefabs are named '{group.Key}'. Prefab names must be unique.", group.First());
            }
        }
    }
}
