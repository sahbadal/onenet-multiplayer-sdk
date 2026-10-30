using System.Collections.Generic;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine.UIElements;

namespace OneNet.Editor
{
    internal static class OneNetSettingsProvider
    {
        internal const string SettingsPath = "Project/OneNet";

        [SettingsProvider]
        private static SettingsProvider Create()
        {
            return new SettingsProvider(SettingsPath, SettingsScope.Project)
            {
                label = "OneNet",
                keywords = new HashSet<string> { "OneNet", "Multiplayer", "Network", "Session", "Voice" },
                activateHandler = (_, root) =>
                {
                    root.style.paddingLeft = 10;
                    root.style.paddingRight = 10;
                    root.style.paddingTop = 6;

                    var title = new Label($"{OneNetInfo.DisplayName}  v{OneNetInfo.Version}");
                    title.style.fontSize = 18;
                    title.style.unityFontStyleAndWeight = UnityEngine.FontStyle.Bold;
                    title.style.marginBottom = 8;
                    root.Add(title);

                    root.Add(new InspectorElement(OneNetSettingsAsset.GetOrCreate()));
                }
            };
        }

        [MenuItem("Tools/OneNet/Settings", priority = 100)]
        private static void Open() => SettingsService.OpenProjectSettings(SettingsPath);
    }
}
