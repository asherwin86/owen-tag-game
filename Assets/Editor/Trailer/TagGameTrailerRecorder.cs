using System;
using System.IO;
using UnityEditor;
using UnityEngine;
#if TAG_RECORDER
using UnityEditor.Recorder;
using UnityEditor.Recorder.Encoder;
using UnityEditor.Recorder.Input;
#endif

namespace TagGame.EditorTools
{
    /// <summary>
    /// Tag Game > Record Trailer: enters Play mode, runs the trailer (TagGame.UI.TrailerDirector) and records it at
    /// 1920x1080, 30 fps with sound to Trailer/TagGame-Trailer-gameplay.mp4 (next to Assets). Needs Unity's free Recorder
    /// package; the menu installs it if it's missing.
    /// </summary>
    public static class TagGameTrailerRecorder
    {
        private const string Pref = "TagGame.RecordTrailerOnEnter";
        private static Type _director;
#if TAG_RECORDER
        private static RecorderController _controller;
#endif

        [MenuItem("Tag Game/Record Trailer (MP4)", priority = 31)]
        public static void Record()
        {
#if TAG_RECORDER
            if (EditorApplication.isPlaying) { Debug.Log("[Trailer] Stop Play mode first, then Record Trailer."); return; }
            var gv = Type.GetType("UnityEditor.GameView,UnityEditor");
            if (gv != null) EditorWindow.GetWindow(gv).Focus();
            EditorPrefs.SetBool(Pref, true);
            EditorApplication.isPlaying = true;
#else
            if (EditorUtility.DisplayDialog("Record Trailer", "Recording needs Unity's free Recorder package. Install it now? (Unity will recompile; then choose Record Trailer again.)", "Install", "Cancel"))
                UnityEditor.PackageManager.Client.Add("com.unity.recorder");
#endif
        }

        [InitializeOnLoadMethod]
        private static void Hook()
        {
            EditorApplication.playModeStateChanged += OnPlayMode;
        }

        private static Type Director => _director ??= Type.GetType("TagGame.UI.TrailerDirector, Assembly-CSharp");

        private static bool Prop(string name)
        {
            var p = Director?.GetProperty(name);
            return p != null && (bool)p.GetValue(null);
        }

        private static void OnPlayMode(PlayModeStateChange s)
        {
            if (s != PlayModeStateChange.EnteredPlayMode || !EditorPrefs.GetBool(Pref, false)) return;
            EditorPrefs.SetBool(Pref, false);
#if TAG_RECORDER
            double at = EditorApplication.timeSinceStartup + 2.5;
            bool started = false;
            EditorApplication.CallbackFunction tick = null;
            tick = () =>
            {
                if (!EditorApplication.isPlaying) { EditorApplication.update -= tick; StopRec(); return; }
                if (!started)
                {
                    if (EditorApplication.timeSinceStartup < at) return;
                    started = true;
                    StartRec();
                    Director?.GetMethod("Run")?.Invoke(null, null);
                    return;
                }
                if (Prop("Done"))
                {
                    EditorApplication.update -= tick;
                    StopRec();
                    EditorApplication.isPlaying = false;
                    string path = Path.GetFullPath("Trailer/TagGame-Trailer-gameplay.mp4");
                    Debug.Log("[Trailer] Saved " + path);
                    EditorUtility.RevealInFinder(path);
                }
            };
            EditorApplication.update += tick;
#endif
        }

#if TAG_RECORDER
        private static void StartRec()
        {
            Directory.CreateDirectory("Trailer");
            var settings = ScriptableObject.CreateInstance<RecorderControllerSettings>();
            var movie = ScriptableObject.CreateInstance<MovieRecorderSettings>();
            movie.name = "Tag Game Trailer";
            movie.Enabled = true;
            movie.EncoderSettings = new CoreEncoderSettings
            {
                Codec = CoreEncoderSettings.OutputCodec.MP4,
                EncodingQuality = CoreEncoderSettings.VideoEncodingQuality.High,
            };
            movie.ImageInputSettings = new GameViewInputSettings { OutputWidth = 1920, OutputHeight = 1080 };
            movie.CaptureAudio = true;
            movie.OutputFile = Path.GetFullPath("Trailer/TagGame-Trailer-gameplay");
            settings.AddRecorderSettings(movie);
            settings.SetRecordModeToManual();
            settings.FrameRate = 30f;
            settings.CapFrameRate = true;
            RecorderOptions.VerboseMode = false;
            _controller = new RecorderController(settings);
            _controller.PrepareRecording();
            _controller.StartRecording();
            Debug.Log("[Trailer] Recording...");
        }

        private static void StopRec()
        {
            if (_controller != null && _controller.IsRecording()) _controller.StopRecording();
            _controller = null;
        }
#endif
    }
}
