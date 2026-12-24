using System.Diagnostics;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;

namespace OneNet.Editor
{
    internal static class MultiplayerTestRunner
    {
        internal const string BuildFolder = "Builds/OneNetTest";
        internal const int MinPlayers = 2;
        internal const int MaxPlayers = 4;

        private const string Title = "OneNet Test";

        internal static BuildTarget ActiveTarget => EditorUserBuildSettings.activeBuildTarget;

        internal static bool IsDesktop(BuildTarget target) =>
            target == BuildTarget.StandaloneWindows ||
            target == BuildTarget.StandaloneWindows64 ||
            target == BuildTarget.StandaloneOSX ||
            target == BuildTarget.StandaloneLinux64;

        internal static string BuildPath(BuildTarget target, string productName)
        {
            string name = string.Join("_", (string.IsNullOrWhiteSpace(productName) ? "Game" : productName)
                .Split(Path.GetInvalidFileNameChars()));

            switch (target)
            {
                case BuildTarget.StandaloneOSX: return $"{BuildFolder}/{name}.app";
                case BuildTarget.StandaloneLinux64: return $"{BuildFolder}/{name}.x86_64";
                default: return $"{BuildFolder}/{name}.exe";
            }
        }

        internal static bool HasBuild
        {
            get
            {
                string path = BuildPath(ActiveTarget, PlayerSettings.productName);
                return File.Exists(path) || Directory.Exists(path);
            }
        }

        public static void BuildAndPlay(int players)
        {
            if (!CanStart()) return;
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            var scene = SceneManager.GetActiveScene();
            if (string.IsNullOrEmpty(scene.path))
            {
                EditorUtility.DisplayDialog(Title, "Save the open scene first.", "OK");
                return;
            }

            EnsureRunInBackground();

            var target = ActiveTarget;
            var options = new BuildPlayerOptions
            {
                scenes = new[] { scene.path },
                locationPathName = BuildPath(target, PlayerSettings.productName),
                target = target,
                targetGroup = BuildPipeline.GetBuildTargetGroup(target),
                options = BuildOptions.Development
            };

            // Test windows can be resized without stretching the picture; the project setting is restored after the build.
            bool resizable = PlayerSettings.resizableWindow;
            PlayerSettings.resizableWindow = true;

            BuildReport report;
            try
            {
                report = BuildPipeline.BuildPlayer(options);
            }
            finally
            {
                PlayerSettings.resizableWindow = resizable;
            }
            if (report.summary.result != BuildResult.Succeeded)
            {
                OneNetLog.Error("Setup", $"Test build failed ({report.summary.result}). See the console for details.");
                return;
            }

            OneNetLog.Info("Setup", $"Test build ready in {report.summary.totalTime.TotalSeconds:0}s.");
            Launch(players);
        }

        public static void PlayWithLastBuild(int players)
        {
            if (!CanStart()) return;

            if (!HasBuild)
            {
                EditorUtility.DisplayDialog(Title, "There is no test build yet. Use Build & Play first.", "OK");
                return;
            }

            EnsureRunInBackground();
            Launch(players);
        }

        public static void RevealBuildFolder()
        {
            Directory.CreateDirectory(BuildFolder);
            EditorUtility.RevealInFinder(BuildFolder);
        }

        private static bool CanStart()
        {
            if (EditorApplication.isPlaying)
            {
                EditorUtility.DisplayDialog(Title, "Stop Play Mode first.", "OK");
                return false;
            }

            if (!IsDesktop(ActiveTarget))
            {
                EditorUtility.DisplayDialog(Title,
                    "Extra players run as a desktop build. Switch the platform to Windows, Mac or Linux in Build Profiles.",
                    "OK");
                return false;
            }

            return true;
        }

        private static void EnsureRunInBackground()
        {
            if (PlayerSettings.runInBackground) return;

            PlayerSettings.runInBackground = true;
            OneNetLog.Info("Setup", "Enabled Run In Background so unfocused game windows keep their connection alive.");
        }

        private static void Launch(int players)
        {
            string path = Path.GetFullPath(BuildPath(ActiveTarget, PlayerSettings.productName));
            int extraInstances = UnityEngine.Mathf.Clamp(players, MinPlayers, MaxPlayers) - 1;

            for (int i = 1; i <= extraInstances; i++)
            {
                string logFile = Path.GetFullPath($"{BuildFolder}/player{i}.log");
                string arguments = $"-screen-fullscreen 0 -screen-width 960 -screen-height 540 -logFile \"{logFile}\"";

                var info = ActiveTarget == BuildTarget.StandaloneOSX
                    ? new ProcessStartInfo("open", $"-n \"{path}\" --args {arguments}")
                    : new ProcessStartInfo(path, arguments) { WorkingDirectory = Path.GetDirectoryName(path) };

                info.UseShellExecute = false;
                Process.Start(info);
            }

            EditorApplication.isPlaying = true;
        }
    }
}
