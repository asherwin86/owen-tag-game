using UnityEditor;
using UnityEngine;

namespace TagGame.EditorTools
{
    /// <summary>Tag Game > Play Trailer: plays the trailer in Play mode without recording (to preview it).</summary>
    public static class TagGameTrailerMenu
    {
        private const string Pref = "TagGame.PlayTrailerOnEnter";

        [MenuItem("Tag Game/Play Trailer (preview)", priority = 30)]
        public static void Play()
        {
            if (EditorApplication.isPlaying) { TagGame.UI.TrailerDirector.Run(); return; }
            EditorPrefs.SetBool(Pref, true);
            EditorApplication.isPlaying = true;
        }

        [InitializeOnLoadMethod]
        private static void Hook()
        {
            EditorApplication.playModeStateChanged += s =>
            {
                if (s != PlayModeStateChange.EnteredPlayMode || !EditorPrefs.GetBool(Pref, false)) return;
                EditorPrefs.SetBool(Pref, false);
                double at = EditorApplication.timeSinceStartup + 2.5;   // let the scene settle (title screen, live feed, avatars)
                EditorApplication.CallbackFunction wait = null;
                wait = () => { if (EditorApplication.timeSinceStartup < at) return; EditorApplication.update -= wait; TagGame.UI.TrailerDirector.Run(); };
                EditorApplication.update += wait;
            };
        }
    }
}
