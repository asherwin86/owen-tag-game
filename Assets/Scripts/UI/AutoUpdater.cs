using System;
using System.Collections;
using System.IO;
using System.Runtime.InteropServices;
using TMPro;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.UI;
using MG = TagGame.Multiplayer.MultiplayerGame;

namespace TagGame.UI
{
    /// <summary>
    /// Auto updates for every version of Tag Game. On start (and every 30 minutes) it reads the website's version.json;
    /// if there's a newer version it shows an "Update available" screen:
    ///  - Web: reloads the page to get the new build.
    ///  - Windows: downloads the new zip, and a small helper swaps the files once the game closes, then reopens it.
    ///  - Android / TV / Meta Quest: downloads the new APK and opens Android's install screen.
    /// If anything goes wrong it offers the download page instead.
    /// </summary>
    public class AutoUpdater : MonoBehaviour
    {
        public const string Site = "https://owen-tag-game.onrender.com/";
        public const string VersionUrl = Site + "version.json";

        [Serializable] private class Info { public string version; public string channel; public string notes; public string windows; public string android; public string page; }

        private Info _latest;
        private GameObject _screen;
        private TMP_Text _title, _body, _status;
        private Image _bar; private RectTransform _barRt;
        private Button _go, _later;
        private bool _busy;
        private string _skipped;

#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")] private static extern void TagReload();
#endif

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoCreate()
        {
            if (Application.isEditor) return;   // never in the editor
            if (FindFirstObjectByType<AutoUpdater>() != null) return;
            var go = new GameObject("AutoUpdater");
            DontDestroyOnLoad(go);
            go.AddComponent<AutoUpdater>();
        }

        private IEnumerator Start()
        {
            CleanOldDownloads();
            yield return new WaitForSecondsRealtime(4f);
            while (true)
            {
                yield return Check();
                yield return new WaitForSecondsRealtime(30f * 60f);
            }
        }

        // ================================================================== checking

        /// <summary>Is version a newer than b? (1.0.10 > 1.0.9)</summary>
        public static bool Newer(string a, string b)
        {
            int[] A = Parse(a), B = Parse(b);
            for (int i = 0; i < 3; i++) if (A[i] != B[i]) return A[i] > B[i];
            return false;
        }

        private static int[] Parse(string v)
        {
            var r = new int[3];
            if (string.IsNullOrEmpty(v)) return r;
            var p = v.Trim().TrimStart('v', 'V').Split('.', '-', ' ');
            for (int i = 0; i < 3 && i < p.Length; i++) int.TryParse(p[i], out r[i]);
            return r;
        }

        private IEnumerator Check()
        {
            if (_busy || (_screen != null && _screen.activeSelf)) yield break;
            using (var req = UnityWebRequest.Get(VersionUrl + "?t=" + DateTime.UtcNow.Ticks))
            {
                req.timeout = 15;
                yield return req.SendWebRequest();
                if (req.result != UnityWebRequest.Result.Success) yield break;
                Info info = null;
                try { info = JsonUtility.FromJson<Info>(req.downloadHandler.text); } catch (Exception) { }
                if (info == null || string.IsNullOrEmpty(info.version)) yield break;
                if (!Newer(info.version, GameVersion.Number) || info.version == _skipped) yield break;
                // only offer it while you're on a menu, never in the middle of a round
                while (InGame()) yield return new WaitForSecondsRealtime(5f);
                _latest = info;
                Show();
            }
        }

        private static bool InGame()
        {
            var flow = FindFirstObjectByType<GameFlowUI>();
            return flow == null || flow.StartPanel == null || !flow.StartPanel.activeInHierarchy;
        }

        // ================================================================== the screen

        private void Show()
        {
            if (_screen == null) Build();
            _screen.SetActive(true);
            _title.text = "UPDATE AVAILABLE: <color=#FFD23F>v" + _latest.version + "</color>";
            _body.text = "You have v" + GameVersion.Number + ".\n" + (string.IsNullOrEmpty(_latest.notes) ? "A new version of Tag Game is ready." : _latest.notes);
            _status.text = Platform() == "web" ? "The page will reload with the new version." : "It downloads, installs and starts again by itself.";
            _barRt.parent.gameObject.SetActive(false);
            _go.interactable = _later.interactable = true;
            if (UnityEngine.EventSystems.EventSystem.current != null) UnityEngine.EventSystems.EventSystem.current.SetSelectedGameObject(_go.gameObject);
        }

        private void Build()
        {
            var canvasGo = new GameObject("UpdateCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            DontDestroyOnLoad(canvasGo);
            var c = canvasGo.GetComponent<Canvas>(); c.renderMode = RenderMode.ScreenSpaceOverlay; c.sortingOrder = 500;
            var cs = canvasGo.GetComponent<CanvasScaler>(); cs.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; cs.referenceResolution = new Vector2(1920f, 1080f); cs.matchWidthOrHeight = 0.5f;
            _screen = MG.MakePanel(canvasGo.transform, "UpdateScreen", new Color(0f, 0f, 0f, 0.6f));
            var card = MG.MakePanel(_screen.transform, "Card", new Color(0.12f, 0.09f, 0.22f, 1f));
            var crt = (RectTransform)card.transform;
            crt.anchorMin = crt.anchorMax = new Vector2(0.5f, 0.5f); crt.sizeDelta = new Vector2(1000f, 560f);
            var ci = card.GetComponent<Image>(); ci.sprite = TitleScreen.Round; ci.type = Image.Type.Sliced;
            var sh = card.AddComponent<Shadow>(); sh.effectColor = new Color(0.3f, 0.1f, 0.5f); sh.effectDistance = new Vector2(0f, -12f);
            var top = new Vector2(0.5f, 1f);
            _title = MG.MakeText(card.transform, "", 54, top, new Vector2(0f, -40f), new Vector2(940f, 70f)); _title.fontStyle = FontStyles.Bold;
            _body = MG.MakeText(card.transform, "", 30, top, new Vector2(0f, -130f), new Vector2(880f, 200f));
            _body.alignment = TextAlignmentOptions.Top; _body.color = new Color(1f, 1f, 1f, 0.85f);
            _status = MG.MakeText(card.transform, "", 24, top, new Vector2(0f, -330f), new Vector2(880f, 40f)); _status.color = new Color(1f, 1f, 1f, 0.6f);
            // progress bar
            var track = MG.MakePanel(card.transform, "Track", new Color(1f, 1f, 1f, 0.12f));
            var trt = (RectTransform)track.transform; trt.anchorMin = trt.anchorMax = top; trt.pivot = top; trt.anchoredPosition = new Vector2(0f, -385f); trt.sizeDelta = new Vector2(820f, 22f);
            var ti = track.GetComponent<Image>(); ti.sprite = TitleScreen.Round; ti.type = Image.Type.Sliced;
            var fill = MG.MakePanel(track.transform, "Fill", TitleScreen.Cyan);
            _barRt = (RectTransform)fill.transform; _barRt.anchorMin = Vector2.zero; _barRt.anchorMax = new Vector2(0f, 1f); _barRt.pivot = new Vector2(0f, 0.5f); _barRt.sizeDelta = Vector2.zero;
            _bar = fill.GetComponent<Image>(); _bar.sprite = TitleScreen.Round; _bar.type = Image.Type.Sliced;
            _go = MG.MakeButton(card.transform, "UPDATE NOW", new Vector2(0.5f, 0f), new Vector2(-170f, 40f), new Vector2(320f, 84f), TitleScreen.Yellow, () => StartCoroutine(Update_()), 34);
            _go.GetComponentInChildren<TMP_Text>().color = new Color(0.1f, 0.06f, 0.18f);
            _later = MG.MakeButton(card.transform, "LATER", new Vector2(0.5f, 0f), new Vector2(170f, 40f), new Vector2(260f, 84f), new Color(0.27f, 0.21f, 0.42f), () => { _skipped = _latest.version; _screen.SetActive(false); }, 30);
            ((RectTransform)_go.transform).pivot = ((RectTransform)_later.transform).pivot = new Vector2(0.5f, 0f);
            MenuSkin.SkinButton(_go); MenuSkin.SkinButton(_later);
        }

        private void Progress(float k, string text)
        {
            _barRt.parent.gameObject.SetActive(true);
            _barRt.anchorMax = new Vector2(Mathf.Clamp01(k), 1f);
            _barRt.sizeDelta = Vector2.zero;
            if (text != null) _status.text = text;
        }

        private static string Platform()
        {
            switch (Application.platform)
            {
                case RuntimePlatform.WebGLPlayer: return "web";
                case RuntimePlatform.WindowsPlayer: return "windows";
                case RuntimePlatform.Android: return "android";
                default: return "other";
            }
        }

        // ================================================================== updating

        private IEnumerator Update_()
        {
            if (_busy) yield break;
            _busy = true;
            _go.interactable = _later.interactable = false;
            string p = Platform();
            if (p == "web")
            {
                _status.text = "Reloading...";
                yield return new WaitForSecondsRealtime(0.4f);
#if UNITY_WEBGL && !UNITY_EDITOR
                TagReload();
#endif
                yield break;
            }
            string url = p == "windows" ? _latest.windows : (p == "android" ? _latest.android : null);
            if (string.IsNullOrEmpty(url)) { Fallback("There's no automatic update for this device yet."); yield break; }

            string dir = Path.Combine(Application.temporaryCachePath, "update");
            try { Directory.CreateDirectory(dir); } catch (Exception) { }
            string file = Path.Combine(dir, p == "windows" ? "TagGame-update.zip" : "TagGame-update.apk");
            using (var req = new UnityWebRequest(url, UnityWebRequest.kHttpVerbGET))
            {
                req.downloadHandler = new DownloadHandlerFile(file) { removeFileOnAbort = true };
                req.timeout = 0;
                var op = req.SendWebRequest();
                while (!op.isDone)
                {
                    ulong total = 0; ulong.TryParse(req.GetResponseHeader("Content-Length") ?? "0", out total);
                    float k = total > 0 ? (float)req.downloadedBytes / total : req.downloadProgress;
                    Progress(k, "Downloading... " + (req.downloadedBytes / (1024f * 1024f)).ToString("F1") + " MB" + (total > 0 ? " of " + (total / (1024f * 1024f)).ToString("F0") + " MB" : ""));
                    yield return null;
                }
                if (req.result != UnityWebRequest.Result.Success) { Fallback("The download didn't work (" + req.error + ")."); yield break; }
            }
            Progress(1f, "Installing...");
            yield return null;
            try
            {
                if (p == "windows") InstallWindows(file, dir);
                else InstallAndroid(file);
            }
            catch (Exception e) { Fallback("Couldn't install it automatically (" + e.Message + ")."); }
        }

        private void Fallback(string why)
        {
            _busy = false;
            _status.text = why + " Opening the download page instead...";
            Application.OpenURL(string.IsNullOrEmpty(_latest?.page) ? Site + "#download" : _latest.page);
            _later.interactable = true;
        }

        /// <summary>Windows: unzip next to the download, then a little batch file waits for the game to close,
        /// copies the new files over the old ones and starts the new version.</summary>
        private void InstallWindows(string zip, string dir)
        {
            string unpacked = Path.Combine(dir, "new");
            if (Directory.Exists(unpacked)) Directory.Delete(unpacked, true);
            System.IO.Compression.ZipFile.ExtractToDirectory(zip, unpacked);
            // the zip may hold the files directly or inside one folder
            string src = unpacked;
            if (!File.Exists(Path.Combine(src, "TagGame.exe")))
                foreach (var d in Directory.GetDirectories(unpacked)) if (File.Exists(Path.Combine(d, "TagGame.exe"))) src = d;
            if (!File.Exists(Path.Combine(src, "TagGame.exe"))) throw new Exception("the download doesn't contain TagGame.exe");
            string game = Path.GetDirectoryName(Application.dataPath);   // the folder TagGame.exe is in
            int pid = System.Diagnostics.Process.GetCurrentProcess().Id;
            string bat = Path.Combine(dir, "apply-update.bat");
            File.WriteAllText(bat,
                "@echo off\r\n" +
                "title Updating Tag Game\r\n" +
                "echo Updating Tag Game, please wait...\r\n" +
                ":wait\r\n" +
                "tasklist /FI \"PID eq " + pid + "\" 2>NUL | find \"" + pid + "\" >NUL && (timeout /t 1 /nobreak >NUL & goto wait)\r\n" +
                "robocopy \"" + src + "\" \"" + game + "\" /E /R:5 /W:1 /NFL /NDL /NJH /NJS >NUL\r\n" +
                "start \"\" \"" + Path.Combine(game, "TagGame.exe") + "\"\r\n" +
                "rmdir /S /Q \"" + unpacked + "\" >NUL 2>&1\r\n" +
                "del \"" + zip + "\" >NUL 2>&1\r\n");
            var psi = new System.Diagnostics.ProcessStartInfo("cmd.exe", "/c \"" + bat + "\"") { UseShellExecute = true, WindowStyle = System.Diagnostics.ProcessWindowStyle.Minimized };
            System.Diagnostics.Process.Start(psi);
            _status.text = "Restarting with the new version...";
            Application.Quit();
        }

        /// <summary>Android / TV / Quest: hand the APK to Android's installer (asks you to confirm; the first time it may ask
        /// you to allow installs from Tag Game).</summary>
        private void InstallAndroid(string apk)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            using (var plugin = new AndroidJavaClass("com.owen.taggame.TagUpdater"))
            {
                var activity = UnityEngine.Android.AndroidApplication.currentActivity;
                string err = plugin.CallStatic<string>("install", activity, apk);
                if (err == "ALLOW")
                {
                    _busy = false; _go.interactable = _later.interactable = true;
                    _status.text = "Allow Tag Game to install updates on the screen that opened, then come back and press UPDATE NOW again.";
                    return;
                }
                if (!string.IsNullOrEmpty(err)) throw new Exception(err);
            }
            _busy = false;
            _status.text = "Confirm the install on the Android screen. The new version opens when it's done.";
#else
            throw new Exception("not on Android");
#endif
        }

        private static void CleanOldDownloads()
        {
            try
            {
                string dir = Path.Combine(Application.temporaryCachePath, "update");
                if (Directory.Exists(dir) && Application.platform != RuntimePlatform.WindowsPlayer) Directory.Delete(dir, true);
            }
            catch (Exception) { }
        }
    }
}
