using System.Collections.Generic;
using UnityEditor;

namespace OneNet.Editor
{
    internal sealed class PlayerPrefabRule : IValidationRule
    {
        public IEnumerable<ValidationIssue> Check(ValidationContext context)
        {
            var settings = context.Settings;
            var prefab = settings.Player.PlayerPrefab;

            if (prefab == null)
            {
                if (settings.Player.AutoSpawn)
                {
                    yield return new ValidationIssue("ON-SETUP-201", ValidationSeverity.Warning,
                        "No player prefab is assigned, so players will not get an avatar.", settings);
                }
                yield break;
            }

            if (!EditorUtility.IsPersistent(prefab))
            {
                yield return new ValidationIssue("ON-SETUP-202", ValidationSeverity.Error,
                    $"Player prefab '{prefab.name}' is a scene object. Assign a prefab asset instead.", prefab);
                yield break;
            }

            if (prefab.GetComponent<NetworkEntity>() != null)
            {
                yield return new ValidationIssue("ON-SETUP-203", ValidationSeverity.Error,
                    $"Player prefab '{prefab.name}' has a NetworkEntity. Avatars are managed by OneNet and must not have one.",
                    prefab, "Remove NetworkEntity", () => PrefabEditing.RemoveComponent<NetworkEntity>(prefab));
            }

            if (prefab.GetComponent<NetworkTransform>() == null)
            {
                yield return new ValidationIssue("ON-SETUP-204", ValidationSeverity.Info,
                    $"Player prefab '{prefab.name}' has no NetworkTransform, so its movement will not sync.",
                    prefab, "Add NetworkTransform", () => PrefabEditing.AddComponent<NetworkTransform>(prefab));
            }

            if (settings.objects.prefabs.Contains(prefab))
            {
                yield return new ValidationIssue("ON-SETUP-205", ValidationSeverity.Warning,
                    $"Player prefab '{prefab.name}' is also in the network prefab list. Avatars are spawned automatically.",
                    settings, "Remove from list",
                    () => SettingsEditing.Modify(settings, "Remove Player Prefab", s => s.objects.prefabs.RemoveAll(p => p == prefab)),
                    true);
            }
        }
    }
}
