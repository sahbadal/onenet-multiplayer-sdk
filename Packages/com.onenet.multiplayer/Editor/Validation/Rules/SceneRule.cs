using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace OneNet.Editor
{
    internal sealed class SceneRule : IValidationRule
    {
        public IEnumerable<ValidationIssue> Check(ValidationContext context)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) yield break;

            foreach (var networkTransform in Object.FindObjectsByType<NetworkTransform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (networkTransform.GetComponent<INetworkIdentity>() != null) continue;

                var go = networkTransform.gameObject;
                yield return new ValidationIssue("ON-SETUP-501", ValidationSeverity.Warning,
                    $"'{go.name}' has a NetworkTransform but no NetworkEntity, so it will not sync.",
                    go, "Add NetworkEntity", () => Undo.AddComponent<NetworkEntity>(go));
            }

            var entities = Object.FindObjectsByType<NetworkEntity>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (var group in entities.GroupBy(entity => ObjectsService.ComputeSceneId(entity.transform)).Where(group => group.Count() > 1))
            {
                string names = string.Join(", ", group.Select(entity => $"'{entity.name}'"));
                yield return new ValidationIssue("ON-SETUP-502", ValidationSeverity.Warning,
                    $"Scene objects {names} resolve to the same network id. Give them unique names.", group.First());
            }
        }
    }
}
