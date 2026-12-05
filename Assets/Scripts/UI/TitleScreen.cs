using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using TagGame.Gameplay;

namespace TagGame.UI
{
    /// <summary>
    /// The title screen: a Tag Game coloured background, the logo and big chunky 3D buttons down the left, and a live
    /// feed on the right showing everything you can do in the game. Restyles the buttons other scripts put on the start
    /// panel, so new buttons slot straight in.
    /// </summary>
    public class TitleScreen : MonoBehaviour
    {
        // Tag Game colours (same as the website)
        public static readonly Color Cyan = new Color(0.18f, 0.9f, 0.84f), Magenta = new Color(0.88f, 0.29f, 1f),
            Yellow = new Color(1f, 0.82f, 0.25f), Pink = new Color(1f, 0.24f, 0.55f), Night = new Color(0.05f, 0.04f, 0.12f),
            Orange = new Color(1f, 0.5f, 0.15f), Purple = new Color(0.55f, 0.32f, 0.95f), Blue = new Color(0.2f, 0.55f, 1f);

        private GameFlowUI _flow;
        private RectTransform _panel, _column, _bg;
        private readonly List<RectTransform> _blobs = new List<RectTransform>();
        private readonly List<Vector2> _blobVel = new List<Vector2>();
        private TMP_Text _logo, _logoShadow;
        private float _restyleAt;
        private readonly HashSet<Button> _styled = new HashSet<Button>();
        private static Sprite _round, _soft;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoCreate()
        {
            if (FindFirstObjectByType<TitleScreen>() != null) return;
            if (FindFirstObjectByType<GameFlowUI>() == null) return;
            new GameObject("TitleScreen").AddComponent<TitleScreen>();
        }

        private IEnumerator Start()
        {
            // let every other script add its start-screen buttons first
            yield return null; yield return null; yield return null;
            _flow = FindFirstObjectByType<GameFlowUI>();
            if (_flow == null || _flow.StartPanel == null) yield break;
            _panel = (RectTransform)_flow.StartPanel.transform;
            Build();
            Restyle();
        }

        // ================================================================== sprites

        /// <summary>A rounded rectangle, lighter at the top and darker at the bottom, with a shiny top edge: tinted, it looks like a solid 3D button face.</summary>
        public static Sprite Round
        {
            get
            {
                if (_round != null) return _round;
                const int S = 64, R = 18;
                var t = new Texture2D(S, S, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
                var px = new Color[S * S];
                for (int y = 0; y < S; y++)
                    for (int x = 0; x < S; x++)
                    {
                        float dx = Mathf.Max(0f, Mathf.Max(R - x - 0.5f, x + 0.5f - (S - R)));
                        float dy = Mathf.Max(0f, Mathf.Max(R - y - 0.5f, y + 0.5f - (S - R)));
                        float d = Mathf.Sqrt(dx * dx + dy * dy);
                        float a = Mathf.Clamp01(R - d + 0.5f);
                        float v = Mathf.Lerp(0.78f, 1f, y / (float)(S - 1));            // darker at the bottom
                        if (y > S - 7 && y < S - 2) v = Mathf.Min(1f, v + 0.12f);        // shiny top edge
                        px[y * S + x] = new Color(v, v, v, a);
                    }
                t.SetPixels(px); t.Apply();
                _round = Sprite.Create(t, new Rect(0, 0, S, S), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(R + 2, R + 2, R + 2, R + 2));
                return _round;
            }
        }

        /// <summary>A soft round glow (for the background blobs).</summary>
        public static Sprite Soft
        {
            get
            {
                if (_soft != null) return _soft;
                const int S = 128;
                var t = new Texture2D(S, S, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
                var px = new Color[S * S];
                for (int y = 0; y < S; y++)
                    for (int x = 0; x < S; x++)
                    {
                        float d = Vector2.Distance(new Vector2(x, y), new Vector2(S / 2f, S / 2f)) / (S / 2f);
                        float a = Mathf.Clamp01(1f - d); a = a * a * (3f - 2f * a);
                        px[y * S + x] = new Color(1f, 1f, 1f, a);
                    }
                t.SetPixels(px); t.Apply();
                _soft = Sprite.Create(t, new Rect(0, 0, S, S), new Vector2(0.5f, 0.5f));
                return _soft;
            }
        }

        private static Texture2D Gradient()
        {
            var t = new Texture2D(2, 64, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < 64; y++)
            {
                Color c = Color.Lerp(new Color(0.03f, 0.02f, 0.08f), new Color(0.14f, 0.06f, 0.26f), y / 63f);
                t.SetPixel(0, y, c); t.SetPixel(1, y, c);
            }
            t.Apply();
            return t;
        }

        // ================================================================== layout

        private void Build()
        {
            var bgImg = _panel.GetComponent<Image>();
            if (bgImg != null) bgImg.color = new Color(0f, 0f, 0f, 0f);

            // background: deep night gradient with drifting Tag Game coloured glows
            _bg = New("TitleBackground", _panel);
            Stretch(_bg);
            _bg.SetAsFirstSibling();
            var raw = _bg.gameObject.AddComponent<RawImage>();
            raw.texture = Gradient(); raw.raycastTarget = false;
            Color[] glow = { Cyan, Magenta, Yellow, Pink, Blue, Magenta };
            for (int i = 0; i < glow.Length; i++)
            {
                var b = New("Glow", _bg);
                b.anchorMin = b.anchorMax = new Vector2(0.5f, 0.5f);
                b.sizeDelta = Vector2.one * Random.Range(700f, 1100f);
                b.anchoredPosition = new Vector2(Random.Range(-900f, 900f), Random.Range(-500f, 500f));
                var im = b.gameObject.AddComponent<Image>();
                im.sprite = Soft; im.raycastTarget = false;
                im.color = new Color(glow[i].r, glow[i].g, glow[i].b, 0.16f);
                _blobs.Add(b); _blobVel.Add(Random.insideUnitCircle.normalized * Random.Range(18f, 40f));
            }
            // a faint grid floor for depth
            for (int i = 0; i < 14; i++)
            {
                var l = New("GridLine", _bg);
                l.anchorMin = new Vector2(0f, 0f); l.anchorMax = new Vector2(1f, 0f);
                l.sizeDelta = new Vector2(0f, 2f);
                l.anchoredPosition = new Vector2(0f, 12f + i * i * 2.2f);
                var im = l.gameObject.AddComponent<Image>(); im.raycastTarget = false;
                im.color = new Color(Magenta.r, Magenta.g, Magenta.b, 0.12f * (1f - i / 14f));
            }

            // left column
            _column = New("MenuColumn", _panel);
            _column.anchorMin = new Vector2(0f, 0f); _column.anchorMax = new Vector2(0f, 1f); _column.pivot = new Vector2(0f, 1f);
            _column.anchoredPosition = new Vector2(70f, -40f);
            _column.sizeDelta = new Vector2(600f, -80f);

            // logo: TAG in cyan, GAME in magenta, with a chunky extruded shadow
            var oldTitle = FindChild(_panel, "Title");
            if (oldTitle != null) oldTitle.gameObject.SetActive(false);
            _logoShadow = Text(_column, "TAG GAME", 112, new Vector2(8f, -8f), new Color(0.2f, 0.05f, 0.35f));
            _logo = Text(_column, "<color=#2EE6D6>TAG</color> <color=#E04BFF>GAME</color>", 112, Vector2.zero, Color.white);
            var tag = Text(_column, "Run. Hide. Tag. Repeat.", 28, new Vector2(4f, -132f), new Color(1f, 1f, 1f, 0.75f));
            tag.fontStyle = FontStyles.Italic;
            var pill = New("BetaPill", _column);
            pill.anchorMin = pill.anchorMax = pill.pivot = new Vector2(0f, 1f);
            pill.anchoredPosition = new Vector2(370f, -138f); pill.sizeDelta = new Vector2(110f, 34f);
            var pim = pill.gameObject.AddComponent<Image>(); pim.sprite = Round; pim.type = Image.Type.Sliced; pim.color = GameVersion.IsBeta ? Pink : Cyan; pim.raycastTarget = false;
            var pt = MG(pill, GameVersion.IsBeta ? "BETA" : "v" + GameVersion.Number, 20); pt.fontStyle = FontStyles.Bold;
            if (!GameVersion.IsBeta) pt.color = Night;

            // live feed on the right
            gameObject.AddComponent<LiveFeed>().Init(_panel);
        }

        /// <summary>Moves every start-screen button into the left column as a big 3D button (runs again if new ones appear).</summary>
        private void Restyle()
        {
            if (_panel == null || _column == null) return;
            var buttons = new List<(Button b, int order, Color c, string label)>();
            foreach (Transform ch in _panel)
            {
                if (ch == _column || ch == _bg) continue;
                var b = ch.GetComponent<Button>();
                if (b == null || _styled.Contains(b)) continue;
                string n = ch.name.ToLowerInvariant();
                if (n.Contains("spectatetoggle")) continue;
                var lbl = ch.GetComponentInChildren<TMP_Text>();
                string text = lbl != null ? lbl.text : ch.name;
                if (n.Contains("start"))
                {
                    buttons.Add((b, 0, Yellow, "PLAY"));
                    // PLAY asks which practice map first
                    b.onClick.RemoveAllListeners();
                    b.onClick.AddListener(() => PracticeMaps.Open(_flow));
                }
                else if (n.Contains("mega")) buttons.Add((b, 1, Orange, "MEGA MODE"));
                else if (n.Contains("multiplayer")) buttons.Add((b, 2, Cyan, "MULTIPLAYER"));
                else if (n.Contains("spectate")) buttons.Add((b, 3, Magenta, "SPECTATE"));
                else if (n.Contains("wardrobe")) buttons.Add((b, 4, Purple, "WARDROBE"));
                else buttons.Add((b, 5, Blue, text.ToUpperInvariant()));
            }
            buttons.Sort((x, y) => x.order.CompareTo(y.order));
            foreach (var e in buttons) { Make3D(e.b, e.c, e.label, e.order == 0); _styled.Add(e.b); }
            LayoutColumn();

            // the old map picker is gone (PLAY asks which map now); the spectators toggle sits under the buttons
            var picker = FindChild(_panel, "MapPicker");
            if (picker != null) Destroy(picker.gameObject);
            var tog = FindChild(_panel, "SpectateToggle");
            if (tog != null)
            {
                var rt = (RectTransform)tog;
                rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0f, 0f);
                rt.anchoredPosition = new Vector2(70f, 64f);
                var ti = tog.GetComponent<Image>();
                if (ti != null) { ti.sprite = Round; ti.type = Image.Type.Sliced; ti.color = new Color(0.27f, 0.21f, 0.42f, 0.9f); }
            }
        }

        private readonly List<RectTransform> _rows = new List<RectTransform>();
        private void LayoutColumn()
        {
            float y = -205f;
            for (int i = 0; i < _rows.Count; i++)
            {
                var r = _rows[i];
                if (r == null) continue;
                bool big = i == 0;
                r.anchoredPosition = new Vector2(0f, y);
                y -= (big ? 112f : 92f);
            }
        }

        /// <summary>A chunky button: a dark "lip" underneath and a shiny face on top that sinks when you press it.</summary>
        private void Make3D(Button b, Color c, string label, bool big)
        {
            var row = New("Btn3D_" + label, _column);
            row.anchorMin = row.anchorMax = row.pivot = new Vector2(0f, 1f);
            Vector2 size = big ? new Vector2(470f, 96f) : new Vector2(430f, 78f);
            row.sizeDelta = size + new Vector2(0f, 10f);
            _rows.Add(row);

            var lip = New("Lip", row);
            lip.anchorMin = lip.anchorMax = lip.pivot = new Vector2(0f, 1f);
            lip.anchoredPosition = new Vector2(0f, -10f); lip.sizeDelta = size;
            var li = lip.gameObject.AddComponent<Image>(); li.sprite = Round; li.type = Image.Type.Sliced; li.raycastTarget = false;
            li.color = new Color(c.r * 0.45f, c.g * 0.45f, c.b * 0.45f, 1f);

            var face = (RectTransform)b.transform;
            face.SetParent(row, false);
            face.anchorMin = face.anchorMax = face.pivot = new Vector2(0f, 1f);
            face.anchoredPosition = Vector2.zero; face.sizeDelta = size; face.localScale = Vector3.one;
            var img = b.GetComponent<Image>();
            if (img != null) { img.sprite = Round; img.type = Image.Type.Sliced; img.color = Color.white; }
            var cb = b.colors;
            cb.normalColor = c; cb.highlightedColor = Color.Lerp(c, Color.white, 0.25f); cb.selectedColor = Color.Lerp(c, Color.white, 0.25f);
            cb.pressedColor = Color.Lerp(c, Color.black, 0.1f); cb.colorMultiplier = 1f; cb.fadeDuration = 0.08f;
            b.colors = cb;
            b.transition = Selectable.Transition.ColorTint;
            var t = b.GetComponentInChildren<TMP_Text>();
            if (t != null)
            {
                t.text = label;
                t.fontSize = big ? 46 : 36; t.fontStyle = FontStyles.Bold; t.characterSpacing = 4f;
                bool dark = c.r + c.g + c.b > 1.9f;   // yellow/cyan buttons get dark writing
                t.color = dark ? new Color(0.1f, 0.06f, 0.18f) : Color.white;
                t.alignment = TextAlignmentOptions.Center;
                var trt = t.rectTransform; trt.anchorMin = Vector2.zero; trt.anchorMax = Vector2.one; trt.offsetMin = trt.offsetMax = Vector2.zero;
            }
            var press = b.gameObject.AddComponent<Press3D>();
            press.Face = face; press.Rest = Vector2.zero;
        }

        // ================================================================== every frame

        private void Update()
        {
            if (_panel == null) return;
            if (!_panel.gameObject.activeInHierarchy) return;
            float dt = Time.unscaledDeltaTime;
            for (int i = 0; i < _blobs.Count; i++)
            {
                var b = _blobs[i];
                Vector2 p = b.anchoredPosition + _blobVel[i] * dt;
                if (Mathf.Abs(p.x) > 1000f) _blobVel[i] = new Vector2(-_blobVel[i].x, _blobVel[i].y);
                if (Mathf.Abs(p.y) > 560f) _blobVel[i] = new Vector2(_blobVel[i].x, -_blobVel[i].y);
                b.anchoredPosition = p;
            }
            if (_logo != null)
            {
                float bob = Mathf.Sin(Time.unscaledTime * 1.6f) * 5f;
                _logo.rectTransform.anchoredPosition = new Vector2(0f, bob);
                _logoShadow.rectTransform.anchoredPosition = new Vector2(8f, bob - 8f);
            }
            if (Time.unscaledTime >= _restyleAt) { _restyleAt = Time.unscaledTime + 1f; Restyle(); }
        }

        // ================================================================== helpers

        private static RectTransform New(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        private static void Stretch(RectTransform rt) { rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero; }

        private static Transform FindChild(Transform t, string name)
        {
            foreach (Transform c in t) if (c.name == name) return c;
            return null;
        }

        private static TMP_Text Text(Transform parent, string s, float size, Vector2 pos, Color c)
        {
            var rt = New("Text", parent);
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = pos; rt.sizeDelta = new Vector2(620f, size * 1.2f);
            var t = rt.gameObject.AddComponent<TextMeshProUGUI>();
            t.text = s; t.fontSize = size; t.color = c; t.fontStyle = FontStyles.Bold; t.richText = true; t.raycastTarget = false;
            t.alignment = TextAlignmentOptions.TopLeft; t.textWrappingMode = TextWrappingModes.NoWrap;
            return t;
        }

        private static TMP_Text MG(Transform parent, string s, float size)
        {
            var rt = New("Text", parent); Stretch(rt);
            var t = rt.gameObject.AddComponent<TextMeshProUGUI>();
            t.text = s; t.fontSize = size; t.alignment = TextAlignmentOptions.Center; t.color = Color.white; t.raycastTarget = false;
            return t;
        }
    }

    /// <summary>Sinks a 3D button's face onto its lip while it's pressed, and lifts it a little on hover/select.</summary>
    public class Press3D : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerEnterHandler, IPointerExitHandler, ISelectHandler, IDeselectHandler
    {
        public RectTransform Face; public Vector2 Rest;
        private bool _down, _over;
        public void OnPointerDown(PointerEventData e) { _down = true; }
        public void OnPointerUp(PointerEventData e) { _down = false; }
        public void OnPointerEnter(PointerEventData e) { _over = true; }
        public void OnPointerExit(PointerEventData e) { _over = false; _down = false; }
        public void OnSelect(BaseEventData e) { _over = true; }
        public void OnDeselect(BaseEventData e) { _over = false; }
        private void Update()
        {
            if (Face == null) return;
            Vector2 want = Rest + (_down ? new Vector2(0f, -8f) : (_over ? new Vector2(0f, 3f) : Vector2.zero));
            Face.anchoredPosition = Vector2.Lerp(Face.anchoredPosition, want, 1f - Mathf.Exp(-25f * Time.unscaledDeltaTime));
            float s = _over && !_down ? 1.03f : 1f;
            Face.localScale = Vector3.Lerp(Face.localScale, Vector3.one * s, 1f - Mathf.Exp(-20f * Time.unscaledDeltaTime));
        }
    }
}
