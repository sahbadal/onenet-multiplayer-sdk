using System.Linq;
using System.Text;
using UnityEditor;

namespace OneNet.Editor
{
    internal static class ProjectReport
    {
        [MenuItem("Tools/OneNet/Copy Project Report", priority = 4)]
        public static void CopyToClipboard()
        {
            EditorGUIUtility.systemCopyBuffer = Build();
            OneNetLog.Info("Setup", "Project report copied to the clipboard.");
        }

        internal static string Build()
        {
            var settings = OneNetSettingsAsset.GetOrCreate();
            var text = new StringBuilder();

            text.AppendLine("OneNet project report");
            text.AppendLine($"- OneNet {OneNetInfo.Version}, Unity {UnityEngine.Application.unityVersion}");

            var backend = BackendRegistry.Resolve(settings.General.BackendId);
            text.AppendLine($"- Backend setting: {settings.General.BackendId}; active: {(backend.IsSuccess ? backend.Value.DisplayName : "none")}");
            text.AppendLine($"- Installed backends: {string.Join(", ", BackendRegistry.All.Select(f => $"{f.Id}{(f.IsAvailable ? "" : " (not configured)")}"))}");
            text.AppendLine($"- Session: topology {settings.Session.Topology}, max players {settings.Session.MaxPlayers}, region {settings.Session.Region}");
            text.AppendLine($"- Player prefab: {(settings.Player.PlayerPrefab != null ? settings.Player.PlayerPrefab.name : "not set")}");
            text.AppendLine($"- Network prefabs: {string.Join(", ", settings.Objects.Prefabs.Where(p => p != null).Select(p => p.name).DefaultIfEmpty("none"))}");
            text.AppendLine($"- Sync: {settings.Sync.SendRate}/s, interpolation delay {settings.Sync.InterpolationDelay:0.###}s");
            text.AppendLine($"- Voice: {(settings.Voice.Enabled ? $"enabled, {settings.Voice.Mode}" : "disabled")}");

            var issues = ValidationRunner.Run(settings);
            text.AppendLine(issues.Count == 0 ? "- Validation: no issues" : "- Validation issues:");
            foreach (var issue in issues) text.AppendLine($"  - [{issue.Severity}] {issue.Code}: {issue.Message}");

            return text.ToString();
        }
    }
}
