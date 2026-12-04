using System;
using UnityEngine;
using UnityEngine.XR;
using TagGame.Gameplay;

namespace TagGame.Platform
{
    /// <summary>
    /// One app for every device. Works out what it's running on - a VR headset (Meta Quest), an Android TV, a phone,
    /// a tablet, a PC or a web browser - and switches the game into the right mode: VR view and hands on a headset,
    /// big text and remote/controller menus on a TV, touch controls on phones and tablets. Keeps checking while the
    /// game runs, so it switches again if things change (VR starts late, a controller is plugged in, the screen changes).
    /// </summary>
    public class DeviceMode : MonoBehaviour
    {
        public enum Mode { PC, Web, Phone, Tablet, TV, VR }

        public static Mode Current { get; private set; } = Mode.PC;
        public static event Action<Mode> Changed;
        public static bool IsVR => Current == Mode.VR;
        public static bool IsTV => Current == Mode.TV;
        public static bool IsTouch => Current == Mode.Phone || Current == Mode.Tablet;
        /// <summary>Force a mode (for testing in the editor): set before Play, or from code.</summary>
        public static Mode? Override;

        private float _checkAt;
        private static bool? _tv;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoCreate()
        {
            if (FindFirstObjectByType<DeviceMode>() != null) return;
            var go = new GameObject("DeviceMode");
            DontDestroyOnLoad(go);
            go.AddComponent<DeviceMode>();
            go.AddComponent<UiNavigator>();
            go.AddComponent<TagGame.VR.VrRig>();
        }

        private void Start() { Check(true); }

        private void Update()
        {
            if (Time.unscaledTime < _checkAt) return;
            _checkAt = Time.unscaledTime + 1.5f;
            Check(false);
        }

        private void Check(bool first)
        {
            var m = Detect();
            if (m == Current && !first) return;
            var old = Current;
            Current = m;
            Apply(m);
            Debug.Log("[Tag Game] Device mode: " + m + (first ? "" : " (was " + old + ")") + "  - " + SystemInfo.deviceModel);
            Changed?.Invoke(m);
        }

        public static Mode Detect()
        {
            if (Override.HasValue) return Override.Value;
            if (XRSettings.isDeviceActive) return Mode.VR;
            if (Application.platform == RuntimePlatform.WebGLPlayer) return Application.isMobilePlatform ? Mode.Phone : Mode.Web;
            if (Application.platform == RuntimePlatform.Android)
            {
                if (IsAndroidTV()) return Mode.TV;
                float dpi = Screen.dpi > 1f ? Screen.dpi : 160f;
                float inches = Mathf.Sqrt(Screen.width * (float)Screen.width + Screen.height * (float)Screen.height) / dpi;
                return inches >= 7f ? Mode.Tablet : Mode.Phone;
            }
            if (Application.platform == RuntimePlatform.IPhonePlayer) return Mode.Phone;
            return Mode.PC;
        }

        /// <summary>Android TV / Google TV / Fire TV: the TV "UI mode" or the TV launcher feature.</summary>
        private static bool IsAndroidTV()
        {
            if (_tv.HasValue) return _tv.Value;
            bool tv = false;
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                var activity = UnityEngine.Android.AndroidApplication.currentActivity;
                using (var ui = activity.Call<AndroidJavaObject>("getSystemService", "uimode"))
                    if (ui != null && ui.Call<int>("getCurrentModeType") == 4) tv = true;      // Configuration.UI_MODE_TYPE_TELEVISION
                using (var pm = activity.Call<AndroidJavaObject>("getPackageManager"))
                    if (pm != null && (pm.Call<bool>("hasSystemFeature", "android.software.leanback") || pm.Call<bool>("hasSystemFeature", "android.hardware.type.television"))) tv = true;
            }
            catch (Exception e) { Debug.Log("[Tag Game] TV check failed: " + e.Message); }
#endif
            _tv = tv;
            return tv;
        }

        private static void Apply(Mode m)
        {
            // touch controls only where there's a touchscreen to use them
            MobileControls.Suppressed = m == Mode.TV || m == Mode.VR || m == Mode.PC;
            // keep phones cool and TVs smooth; let PCs go all out
            TagGame.Juice.Performance.MaxScale = m == Mode.PC || m == Mode.Web ? 1.5f : 1f;
            if (Application.platform == RuntimePlatform.Android && m != Mode.VR) Application.targetFrameRate = 60;
            Screen.sleepTimeout = SleepTimeout.NeverSleep;
        }
    }
}
