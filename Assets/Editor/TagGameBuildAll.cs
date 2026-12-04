using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace TagGame.EditorTools
{
    /// <summary>
    /// Builds the game for every platform in one go: Android APK (phone, TV and Meta Quest), Windows and Web.
    /// Results are written to Temp/claude/build-report.txt as well as the Console.
    /// </summary>
    public static class TagGameBuildAll
    {
        private const string Report = "Temp/claude/build-report.txt";

        [MenuItem("Tag Game/Build All (Android, Windows, Web)", priority = 10)]
        public static void BuildAll() => Run(true, true, true);

        [MenuItem("Tag Game/Build Windows + Web", priority = 11)]
        public static void BuildWindowsAndWeb() => Run(false, true, true);

        [MenuItem("Tag Game/Build Android APK", priority = 12)]
        public static void BuildAndroid() => Run(true, false, false);

        private static void Run(bool android, bool windows, bool web)
        {
            Directory.CreateDirectory("Temp/claude");
            File.WriteAllText(Report, "Tag Game build started " + DateTime.Now + "  (" + TagGame.UI.GameVersion.Label + ")\n");
            string[] scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
            var start = EditorUserBuildSettings.activeBuildTarget;
            // build the platform Unity is already on first (saves one slow platform switch)
            var order = new System.Collections.Generic.List<BuildTarget>();
            if (android) order.Add(BuildTarget.Android);
            if (windows) order.Add(BuildTarget.StandaloneWindows64);
            if (web) order.Add(BuildTarget.WebGL);
            if (order.Remove(start)) order.Insert(0, start);
            bool allOk = true;
            foreach (var t in order)
            {
                string path = t == BuildTarget.Android ? "AndroidBuild/TagGame.apk"
                            : t == BuildTarget.StandaloneWindows64 ? "WindowsBuild/TagGame.exe" : "WebBuild";
                Directory.CreateDirectory(t == BuildTarget.WebGL ? "WebBuild" : Path.GetDirectoryName(path));
                Log("Building " + t + " -> " + path + " ...");
                BuildReport r;
                try
                {
                    r = BuildPipeline.BuildPlayer(new BuildPlayerOptions { scenes = scenes, locationPathName = path, target = t, options = BuildOptions.None });
                }
                catch (Exception e) { Log("  FAILED: " + e.Message); allOk = false; continue; }
                var s = r.summary;
                Log("  " + s.result + " in " + s.totalTime.ToString(@"mm\:ss") + ", " + (s.totalSize / (1024f * 1024f)).ToString("F1") + " MB, " + s.totalErrors + " errors");
                if (s.result != BuildResult.Succeeded)
                {
                    allOk = false;
                    foreach (var st in r.steps) foreach (var m in st.messages)
                        if (m.type == LogType.Error || m.type == LogType.Exception) Log("    " + m.content);
                }
            }
            Log(allOk ? "ALL DONE" : "FINISHED WITH ERRORS");
            EditorUtility.DisplayDialog("Tag Game builds", File.ReadAllText(Report), "OK");
        }

        private static void Log(string line)
        {
            Debug.Log("[Build] " + line);
            File.AppendAllText(Report, line + "\n");
        }
    }
}
