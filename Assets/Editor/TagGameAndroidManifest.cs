using System.IO;
using UnityEditor.Android;
using UnityEngine;

namespace TagGame.EditorTools
{
    /// <summary>
    /// Android builds: lets the auto updater install new versions (the "install unknown apps" permission) and share the
    /// downloaded APK with Android's installer (TagUpdater.Provider, see Assets/Plugins/Android/TagUpdater.java).
    /// </summary>
    public class TagGameAndroidManifest : IPostGenerateGradleAndroidProject
    {
        public int callbackOrder => 50;

        public void OnPostGenerateGradleAndroidProject(string path)
        {
            string manifest = Path.Combine(path, "src", "main", "AndroidManifest.xml");
            if (!File.Exists(manifest)) { Debug.LogWarning("[Tag Game] AndroidManifest not found at " + manifest); return; }
            string xml = File.ReadAllText(manifest);
            bool changed = false;
            if (!xml.Contains("android.permission.REQUEST_INSTALL_PACKAGES"))
            {
                int app = xml.IndexOf("<application");
                if (app > 0) { xml = xml.Insert(app, "<uses-permission android:name=\"android.permission.REQUEST_INSTALL_PACKAGES\" />\n  "); changed = true; }
            }
            if (!xml.Contains("TagUpdater$Provider"))
            {
                const string provider = "    <provider android:name=\"com.owen.taggame.TagUpdater$Provider\" android:authorities=\"${applicationId}.tagupdate\" android:exported=\"false\" android:grantUriPermissions=\"true\" />\n  ";
                int end = xml.LastIndexOf("</application>");
                if (end > 0) { xml = xml.Insert(end, provider); changed = true; }
                else
                {
                    // <application ... /> written as an empty element: open it up
                    int app = xml.IndexOf("<application");
                    int close = app >= 0 ? xml.IndexOf("/>", app) : -1;
                    if (close > 0) { xml = xml.Remove(close, 2).Insert(close, ">\n" + provider + "</application>"); changed = true; }
                }
            }
            if (changed) { File.WriteAllText(manifest, xml); Debug.Log("[Tag Game] Android manifest: auto-update install permission and provider added"); }
        }
    }
}
