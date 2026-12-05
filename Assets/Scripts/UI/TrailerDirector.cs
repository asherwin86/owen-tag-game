using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using TagGame.Avatars;
using TagGame.Gameplay;
using TagGame.Maps;
using TagGame.Mega;

namespace TagGame.UI
{
    /// <summary>
    /// The Tag Game trailer, played live in the real game: a practice chase in the Arena, a fly-over of the City map,
    /// Mega Mode crowds and traffic, a dance, the Wardrobe, then the platforms and the v1.0 logo, with title cards over
    /// the top (cinema bars, Tag Game colours). Start it with Tag Game > Record Trailer (records an MP4) or
    /// Tag Game > Play Trailer. About a minute long. Everything it changes (your look, Mega settings) is put back.
    /// </summary>
    public class TrailerDirector : MonoBehaviour
    {
        public static bool Running { get; private set; }
        public static bool Done { get; private set; }

        public static void Run()
        {
            if (Running) return;
            Done = false;
            new GameObject("TrailerDirector").AddComponent<TrailerDirector>();
        }

        private PlayerController _player;
        private GameFlowUI _flow;
        private Camera _cam;
        private FollowCamera _follow;
        private Canvas _overlay;
        private RectTransform _barTop, _barBottom;
        private Image _black;
        private TMP_Text _big, _small, _caption;
        private readonly List<Canvas> _hidden = new List<Canvas>();
        private Vector3 _camPos; private Quaternion _camRot; private bool _camSet;
        private bool _drivePlayer;
        private string _savedLook;
        private int _savedBots = -1, _savedCountry = -1;

        // ================================================================== the running order

        private IEnumerator Start()
        {
            Running = true;
            Time.timeScale = 1f;
            _player = FindFirstObjectByType<PlayerController>();
            _flow = FindFirstObjectByType<GameFlowUI>();
            _cam = Camera.main;
            _follow = _cam != null ? _cam.GetComponent<FollowCamera>() : null;
            if (_player == null || _flow == null || _cam == null) { Finish(); yield break; }
            _savedLook = JsonUtility.ToJson(AvatarData.Current);
            BuildOverlay();
            if (_follow != null) _follow.enabled = false;

            // 0. cold open
            _black.color = Color.black;
            yield return Card("OWEN PRESENTS", "", 2.4f, keepBlack: true);

            // 1. practice in the Arena: the chase
            if (MapManager.I != null) MapManager.I.Select(0);
            _flow.StartPractice();
            _drivePlayer = true;
            yield return Shot(4.2f, t => Orbit(_player.transform.position, 7.5f - t * 0.6f, 3.2f, 40f + t * 22f), "", "");
            yield return Shot(4.5f, t => Behind(_player.transform, 5.5f, 2.4f), "RUN.", "");
            yield return Shot(4.5f, t => Low(_player.transform, t), "CHASE.", "");
            yield return Shot(3.5f, t => Orbit(_player.transform.position, 5.5f, 2.0f, 200f + t * 35f), "TAG.", "Touch them while you're IT to pass it on");
            _drivePlayer = false;
            PlayerController.ExternalMove = Vector2.zero; PlayerController.ExternalSprint = false;

            // 2. the City map from the air
            var tgm = FindFirstObjectByType<TagGameManager>();
            if (tgm != null) tgm.QuitToMenu();
            if (MapManager.I != null) MapManager.I.Select(2);
            _flow.StartPractice();
            _drivePlayer = true;
            yield return Shot(5f, t => Fly(_player.transform.position, t, 5f, 70f, 28f), "HUGE MAPS", "Arena, School and City");
            _drivePlayer = false;
            PlayerController.ExternalMove = Vector2.zero; PlayerController.ExternalSprint = false;
            if (tgm != null) tgm.QuitToMenu();
            if (MapManager.I != null) MapManager.I.Select(0);

            // 3. Mega Mode
            yield return Card("MEGA MODE", "", 1.6f, keepBlack: false);
            var mega = MegaGame.I;
            if (mega != null)
            {
                _savedBots = mega.BotChoice; _savedCountry = mega.StartCountry;
                _flow.StartPanel.SetActive(false);
                mega.StartCountry = 0;
                mega.SetBotChoice(2);
                _black.color = Color.black;
                mega.Begin();
                Vector3 me() => _player.transform.position;
                yield return Shot(1.5f, t => Fly(me(), 0f, 1f, 140f, 60f), "", "", keepBlack: true);   // let the city stream in
                yield return Fade(false, 0.5f);
                yield return Shot(6f, t => Fly(me(), t, 6f, 150f, 55f), "WHOLE CITIES", "Countries joined by planes. Up to a trillion bots.");
                yield return Shot(5f, t => Orbit(me(), 14f, 2.2f, t * 18f), "EVERYONE IS PLAYING", "");

                // 4. traffic
                MegaCars.Car car = null; float best = 1e9f;
                if (MegaCars.I != null)
                    foreach (var c in MegaCars.I.Cars)
                    {
                        if (c == null || c.T == null) continue;
                        float d = (c.T.position - me()).sqrMagnitude;
                        if (d < best && d < 300f * 300f) { best = d; car = c; }
                    }
                if (car != null)
                    yield return Shot(6f, t => car.T != null ? Behind(car.T, 9f, 3.4f, 4f) : Fly(me(), t, 6f, 60f, 20f), "DRIVE", "Self-driving, traffic lights and auto park");

                // 5. dance
                var dance = FindFirstObjectByType<MegaDance>();
                if (dance != null) dance.Dance(Random.Range(0, MegaDance.Names.Length));
                yield return Shot(5f, t => Orbit(me() + Vector3.up * 0.2f, 4.2f, 1.6f, 160f + t * 40f), "DANCE", "");
                mega.Quit();
                if (_savedBots >= 0) mega.SetBotChoice(_savedBots);
                if (_savedCountry >= 0) mega.StartCountry = _savedCountry;
            }

            // 6. the wardrobe
            _flow.StartPanel.SetActive(true);
            if (Wardrobe.I != null)
            {
                Wardrobe.I.OpenRoom();
                StartCoroutine(Outfits(6f));
                yield return Shot(6f, t => Orbit(_player.transform.position + Vector3.up * 0.4f, 3.1f, 0.6f, 180f + Mathf.Sin(t * 0.8f) * 50f), "MAKE IT YOU", "Hats, glasses, clothes, hair. Grab them in VR.");
                Wardrobe.I.CloseRoom();
            }
            RestoreLook();

            // 7. everywhere + logo
            yield return Card("PLAY ANYWHERE", "PC  ·  Web  ·  Phone  ·  Android TV  ·  Meta Quest VR", 3.2f, keepBlack: true);
            yield return Logo(5f);
            Finish();
        }

        // ================================================================== shots and cards

        private delegate (Vector3 pos, Vector3 look) CamPath(float t);

        private IEnumerator Shot(float seconds, CamPath path, string title, string sub, bool keepBlack = false)
        {
            _caption.text = string.IsNullOrEmpty(title) ? "" : title + (string.IsNullOrEmpty(sub) ? "" : "\n<size=40%><color=#FFFFFFCC>" + sub + "</color></size>");
            _camSet = false;
            for (float t = 0f; t < seconds; t += Time.deltaTime)
            {
                var (p, l) = path(t);
                Vector3 dir = l - p;
                Quaternion r = dir.sqrMagnitude > 0.001f ? Quaternion.LookRotation(dir.normalized, Vector3.up) : _cam.transform.rotation;
                if (!_camSet) { _camPos = p; _camRot = r; _camSet = true; }
                float k = 1f - Mathf.Exp(-6f * Time.deltaTime);
                _camPos = Vector3.Lerp(_camPos, p, k); _camRot = Quaternion.Slerp(_camRot, r, k);
                if (!keepBlack)
                {
                    // fade in/out at the ends of each shot, and the caption slides up
                    float edge = Mathf.Min(t, seconds - t);
                    _black.color = new Color(0f, 0f, 0f, Mathf.Clamp01(1f - edge / 0.3f));
                }
                float ct = Mathf.Clamp01((t - 0.3f) / 0.4f) * Mathf.Clamp01((seconds - t) / 0.3f);
                _caption.alpha = ct;
                _caption.rectTransform.anchoredPosition = new Vector2(90f, 150f + (1f - ct) * -20f);
                yield return null;
            }
            _caption.text = "";
        }

        private IEnumerator Card(string big, string small, float seconds, bool keepBlack)
        {
            _black.color = Color.black;
            _big.text = big; _small.text = small;
            for (float t = 0f; t < seconds; t += Time.deltaTime)
            {
                float a = Mathf.Clamp01(t / 0.35f) * Mathf.Clamp01((seconds - t) / 0.35f);
                _big.alpha = a; _small.alpha = a;
                float s = 1f + (1f - Mathf.Clamp01(t / 0.5f)) * 0.15f;
                _big.rectTransform.localScale = new Vector3(s, s, 1f);
                yield return null;
            }
            _big.text = ""; _small.text = "";
            if (!keepBlack) _black.color = new Color(0f, 0f, 0f, 1f);
        }

        private IEnumerator Fade(bool toBlack, float seconds)
        {
            for (float t = 0f; t < seconds; t += Time.deltaTime)
            {
                float k = t / seconds;
                _black.color = new Color(0f, 0f, 0f, toBlack ? k : 1f - k);
                yield return null;
            }
            _black.color = new Color(0f, 0f, 0f, toBlack ? 1f : 0f);
        }

        private IEnumerator Logo(float seconds)
        {
            _black.color = Color.black;
            _big.text = "<color=#2EE6D6>TAG</color> <color=#E04BFF>GAME</color>";
            _small.text = "<color=#FFD23F>VERSION 1.0  ·  OUT NOW</color>\n<size=70%>Play free at owen-tag-game.onrender.com</size>";
            for (float t = 0f; t < seconds; t += Time.deltaTime)
            {
                float a = Mathf.Clamp01(t / 0.5f) * Mathf.Clamp01((seconds - t) / 0.6f);
                _big.alpha = a; _small.alpha = Mathf.Clamp01((t - 0.6f) / 0.5f) * Mathf.Clamp01((seconds - t) / 0.6f);
                float s = 1.25f - Mathf.SmoothStep(0f, 0.25f, Mathf.Clamp01(t / 0.8f));
                _big.rectTransform.localScale = new Vector3(s, s, 1f);
                yield return null;
            }
            _big.text = ""; _small.text = "";
        }

        private IEnumerator Outfits(float seconds)
        {
            string[] tops = { "hoodie", "jacket", "suit", "jersey", "tshirt" }, hats = { "cap", "crown", "cowboy", "headphones", "" }, glasses = { "sunglasses", "", "goggles", "round", "" };
            int n = tops.Length;
            for (int i = 0; i < n; i++)
            {
                var d = AvatarData.Current;
                d.Top = tops[i]; d.TopColor = (i * 3 + 1) % Palette.Clothes.Length;
                d.Hat = hats[i]; d.HatColor = (i * 5 + 3) % Palette.Clothes.Length;
                d.Glasses = glasses[i]; d.Hair = 1 + i % 5; d.HairColor = i % Palette.Hair.Length;
                AvatarData.Touch();
                TagGame.Juice.GameAudio.Play("pickup", 0.5f, 1.1f + i * 0.05f);
                yield return new WaitForSeconds(seconds / n);
            }
        }

        private void RestoreLook()
        {
            if (string.IsNullOrEmpty(_savedLook)) return;
            JsonUtility.FromJsonOverwrite(_savedLook, AvatarData.Current);
            AvatarData.Touch();
        }

        // ================================================================== camera paths

        private static (Vector3, Vector3) Orbit(Vector3 c, float dist, float height, float deg)
        {
            float a = deg * Mathf.Deg2Rad;
            return (c + new Vector3(Mathf.Sin(a) * dist, height, Mathf.Cos(a) * dist), c + Vector3.up * 0.9f);
        }

        private static (Vector3, Vector3) Behind(Transform t, float dist, float height, float ahead = 3f)
        {
            Vector3 f = t.forward; f.y = 0f; if (f.sqrMagnitude < 0.01f) f = Vector3.forward; f.Normalize();
            return (t.position - f * dist + Vector3.up * height, t.position + f * ahead + Vector3.up * 0.8f);
        }

        private static (Vector3, Vector3) Low(Transform t, float time)
        {
            Vector3 f = t.forward; f.y = 0f; if (f.sqrMagnitude < 0.01f) f = Vector3.forward; f.Normalize();
            Vector3 side = Vector3.Cross(Vector3.up, f);
            return (t.position + f * 4f + side * 2.2f + Vector3.up * 0.4f, t.position + Vector3.up * 0.9f);
        }

        private static (Vector3, Vector3) Fly(Vector3 c, float t, float len, float height, float back)
        {
            float k = len > 0f ? t / len : 0f;
            return (c + new Vector3(-back + k * back * 1.2f, height - k * height * 0.25f, -back * 1.4f), c + new Vector3(k * 20f, 0f, 30f));
        }

        // ================================================================== every frame

        private void LateUpdate()
        {
            // only the trailer's own titles show (no HUD, pop-ups or menus)
            foreach (var c in FindObjectsByType<Canvas>(FindObjectsInactive.Exclude))
                if (c != _overlay && c.isRootCanvas && c.enabled && c.renderMode != RenderMode.WorldSpace) { c.enabled = false; _hidden.Add(c); }
            if (_follow != null && _follow.enabled) _follow.enabled = false;
            if (_camSet && _cam != null) _cam.transform.SetPositionAndRotation(_camPos, _camRot);
        }

        private void Update()
        {
            if (!_drivePlayer || _player == null || _cam == null) return;
            // the player plays by itself: runs from IT, or chases the nearest tiger when it's IT
            var tgm = FindFirstObjectByType<TagGameManager>();
            if (tgm == null) return;
            Vector3 me = _player.transform.position, dir = Vector3.zero;
            if (tgm.IsIt(_player.transform))
            {
                var target = tgm.NearestRunnerFor(_player.transform);
                if (target != null) dir = target.position - me;
            }
            else if (tgm.ItTransform != null)
            {
                Vector3 away = me - tgm.ItTransform.position; away.y = 0f;
                Vector3 home = _player.HomePosition - me; home.y = 0f;
                dir = away.normalized * 1f + Vector3.Cross(Vector3.up, away.normalized) * 0.6f + home.normalized * Mathf.Clamp01(home.magnitude / 25f) * 1.2f;
            }
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.01f) { PlayerController.ExternalMove = Vector2.zero; return; }
            // never run off the edge of the map: if there's no ground a few metres ahead, head back to the middle
            Vector3 probe = me + dir.normalized * 3f + Vector3.up * 3f;
            if (!Physics.Raycast(probe, Vector3.down, 10f, ~0, QueryTriggerInteraction.Ignore))
            {
                Vector3 back = _player.HomePosition - me; back.y = 0f;
                dir = back.sqrMagnitude > 0.01f ? back : -dir;
            }
            // movement input is relative to the camera's facing
            Vector3 local = Quaternion.Inverse(Quaternion.Euler(0f, _cam.transform.eulerAngles.y, 0f)) * dir.normalized;
            PlayerController.ExternalMove = new Vector2(local.x, local.z);
            PlayerController.ExternalSprint = true;
        }

        private void Finish()
        {
            PlayerController.ExternalMove = Vector2.zero; PlayerController.ExternalSprint = false;
            RestoreLook();
            foreach (var c in _hidden) if (c != null) c.enabled = true;
            if (_follow != null) _follow.enabled = true;
            if (_flow != null && _flow.StartPanel != null) _flow.StartPanel.SetActive(true);
            if (_overlay != null) Destroy(_overlay.gameObject);
            Running = false; Done = true;
            Destroy(gameObject);
        }

        // ================================================================== overlay

        private void BuildOverlay()
        {
            var go = new GameObject("TrailerOverlay", typeof(Canvas), typeof(CanvasScaler));
            _overlay = go.GetComponent<Canvas>(); _overlay.renderMode = RenderMode.ScreenSpaceOverlay; _overlay.sortingOrder = 999;
            var cs = go.GetComponent<CanvasScaler>(); cs.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; cs.referenceResolution = new Vector2(1920f, 1080f); cs.matchWidthOrHeight = 0.5f;
            _black = Img(go.transform, "Black", Vector2.zero, Vector2.one, Color.black);
            // cinema bars
            _barTop = Img(go.transform, "BarTop", new Vector2(0f, 1f), new Vector2(1f, 1f), Color.black).rectTransform;
            _barTop.pivot = new Vector2(0.5f, 1f); _barTop.sizeDelta = new Vector2(0f, 110f);
            _barBottom = Img(go.transform, "BarBottom", Vector2.zero, new Vector2(1f, 0f), Color.black).rectTransform;
            _barBottom.pivot = new Vector2(0.5f, 0f); _barBottom.sizeDelta = new Vector2(0f, 110f);
            _big = Txt(go.transform, 150f, new Vector2(0.5f, 0.5f), new Vector2(0f, 50f), new Vector2(1800f, 260f), TextAlignmentOptions.Center);
            _small = Txt(go.transform, 44f, new Vector2(0.5f, 0.5f), new Vector2(0f, -120f), new Vector2(1700f, 140f), TextAlignmentOptions.Top);
            _small.fontStyle = FontStyles.Bold;
            _caption = Txt(go.transform, 96f, new Vector2(0f, 0f), new Vector2(90f, 150f), new Vector2(1600f, 220f), TextAlignmentOptions.BottomLeft);
            _caption.rectTransform.pivot = new Vector2(0f, 0f);
            _caption.color = TitleScreen.Yellow;
            _caption.outlineWidth = 0.18f; _caption.outlineColor = new Color32(30, 10, 50, 255);
        }

        private static Image Img(Transform p, string name, Vector2 min, Vector2 max, Color c)
        {
            var g = new GameObject(name, typeof(RectTransform), typeof(Image));
            g.transform.SetParent(p, false);
            var rt = (RectTransform)g.transform; rt.anchorMin = min; rt.anchorMax = max; rt.offsetMin = rt.offsetMax = Vector2.zero;
            var i = g.GetComponent<Image>(); i.color = c; i.raycastTarget = false;
            return i;
        }

        private static TMP_Text Txt(Transform p, float size, Vector2 anchor, Vector2 pos, Vector2 dim, TextAlignmentOptions align)
        {
            var g = new GameObject("Text", typeof(RectTransform));
            g.transform.SetParent(p, false);
            var rt = (RectTransform)g.transform; rt.anchorMin = rt.anchorMax = rt.pivot = anchor; rt.anchoredPosition = pos; rt.sizeDelta = dim;
            var t = g.AddComponent<TextMeshProUGUI>();
            t.fontSize = size; t.fontStyle = FontStyles.Bold; t.alignment = align; t.color = Color.white; t.richText = true; t.raycastTarget = false;
            t.characterSpacing = 4f; t.textWrappingMode = TextWrappingModes.NoWrap;
            t.enableAutoSizing = true; t.fontSizeMax = size; t.fontSizeMin = size * 0.4f;
            return t;
        }
    }
}
