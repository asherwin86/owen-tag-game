using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace TagGame.UI
{
    /// <summary>
    /// Gives every menu screen the title screen's look: the night-purple background with drifting Tag Game coloured
    /// glows, and chunky rounded 3D buttons with a lip underneath that sink when you press them. It finds the menu
    /// panels by name (Mega Mode setup, multiplayer, spectate, pause, results, wardrobe...) and restyles whatever
    /// buttons they have, including ones added later, without changing what any button does.
    /// </summary>
    public class MenuSkin : MonoBehaviour
    {
        /// <summary>Menu panels and how see-through their background is (pause/results screens show a bit of the game).</summary>
        private static readonly Dictionary<string, float> Panels = new Dictionary<string, float>
        {
            { "MegaSetup", 0.97f }, { "MegaLoading", 0.97f }, { "MenuPanel", 0.97f }, { "RoomPanel", 0.95f }, { "SpectateList", 0.95f },
            { "PlaneMenu", 0.9f }, { "MegaPause", 0.88f }, { "MegaResults", 0.9f }, { "ResultsPanel", 0.9f },
            { "PausePanel", 0.88f }, { "GameOverPanel", 0.9f },
        };
        /// <summary>Canvases whose every button gets the 3D look.</summary>
        private static readonly HashSet<string> ButtonCanvases = new HashSet<string> { "WardrobeCanvas" };

        private readonly HashSet<int> _skinnedPanels = new HashSet<int>();
        private float _scanAt;
        private static readonly List<(RectTransform t, Vector2 v)> Glows = new List<(RectTransform, Vector2)>();
        private static Texture2D _grad;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoCreate()
        {
            if (FindFirstObjectByType<MenuSkin>() != null) return;
            var go = new GameObject("MenuSkin");
            DontDestroyOnLoad(go);
            go.AddComponent<MenuSkin>();
        }

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;
            for (int i = Glows.Count - 1; i >= 0; i--)
            {
                var (t, v) = Glows[i];
                if (t == null) { Glows.RemoveAt(i); continue; }
                if (!t.gameObject.activeInHierarchy) continue;
                Vector2 p = t.anchoredPosition + v * dt;
                if (Mathf.Abs(p.x) > 1000f) v.x = -v.x;
                if (Mathf.Abs(p.y) > 560f) v.y = -v.y;
                t.anchoredPosition = p;
                Glows[i] = (t, v);
            }
            if (Time.unscaledTime < _scanAt) return;
            _scanAt = Time.unscaledTime + 0.4f;
            Scan();
        }

        private void Scan()
        {
            foreach (var c in FindObjectsByType<Canvas>(FindObjectsInactive.Exclude))
            {
                if (!c.isRootCanvas) continue;
                if (ButtonCanvases.Contains(c.name))
                {
                    foreach (var b in c.GetComponentsInChildren<Button>(false)) SkinButton(b);
                    var panel = c.transform.Find("Panel") as RectTransform;
                    if (panel != null && _skinnedPanels.Add(panel.GetInstanceIdSafe())) Background(panel, 0.9f, false);
                    continue;
                }
                Walk(c.transform, 0);
            }
        }

        private void Walk(Transform t, int depth)
        {
            if (depth > 3) return;
            foreach (Transform ch in t)
            {
                if (!ch.gameObject.activeInHierarchy) continue;
                if (Panels.TryGetValue(ch.name, out float alpha) && ch is RectTransform rt)
                {
                    if (_skinnedPanels.Add(rt.GetInstanceIdSafe())) Background(rt, alpha, true);
                    foreach (var b in ch.GetComponentsInChildren<Button>(false)) SkinButton(b);
                    foreach (var f in ch.GetComponentsInChildren<TMP_InputField>(false)) SkinField(f);
                    continue;
                }
                Walk(ch, depth + 1);
            }
        }

        // ================================================================== pieces

        public static Texture2D Gradient
        {
            get
            {
                if (_grad != null) return _grad;
                _grad = new Texture2D(2, 64, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
                for (int y = 0; y < 64; y++)
                {
                    Color c = Color.Lerp(new Color(0.03f, 0.02f, 0.08f), new Color(0.14f, 0.06f, 0.26f), y / 63f);
                    _grad.SetPixel(0, y, c); _grad.SetPixel(1, y, c);
                }
                _grad.Apply();
                return _grad;
            }
        }

        /// <summary>The night background with drifting glows, put behind everything on a panel.</summary>
        public static void Background(RectTransform panel, float alpha, bool glows)
        {
            var img = panel.GetComponent<Image>();
            if (img != null) img.color = new Color(0f, 0f, 0f, 0f);
            var bg = new GameObject("SkinBackground", typeof(RectTransform)).transform as RectTransform;
            bg.SetParent(panel, false);
            bg.anchorMin = Vector2.zero; bg.anchorMax = Vector2.one; bg.offsetMin = bg.offsetMax = Vector2.zero;
            bg.SetAsFirstSibling();
            var raw = bg.gameObject.AddComponent<RawImage>();
            raw.texture = Gradient; raw.color = new Color(1f, 1f, 1f, alpha); raw.raycastTarget = img != null && img.raycastTarget;
            if (!glows) return;
            Color[] cols = { TitleScreen.Cyan, TitleScreen.Magenta, TitleScreen.Yellow, TitleScreen.Pink };
            for (int i = 0; i < cols.Length; i++)
            {
                var g = new GameObject("Glow", typeof(RectTransform)).transform as RectTransform;
                g.SetParent(bg, false);
                g.anchorMin = g.anchorMax = new Vector2(0.5f, 0.5f);
                g.sizeDelta = Vector2.one * Random.Range(700f, 1050f);
                g.anchoredPosition = new Vector2(Random.Range(-900f, 900f), Random.Range(-500f, 500f));
                var gi = g.gameObject.AddComponent<Image>();
                gi.sprite = TitleScreen.Soft; gi.raycastTarget = false;
                gi.color = new Color(cols[i].r, cols[i].g, cols[i].b, 0.14f * alpha);
                Glows.Add((g, Random.insideUnitCircle.normalized * Random.Range(16f, 34f)));
            }
        }

        /// <summary>Turns a plain button into a chunky rounded 3D one (keeps its colour, size and what it does).</summary>
        public static void SkinButton(Button b)
        {
            if (b == null || b.GetComponent<Press3D>() != null || b.GetComponent<Btn3D>() != null) return;
            var img = b.targetGraphic as Image ?? b.GetComponent<Image>();
            if (img == null) return;
            // drab grey buttons get a Tag Game night-purple instead
            Color c = img.color;
            img.color = Btn3D.Brighten(new Color(c.r, c.g, c.b, Mathf.Max(c.a, 0.95f)));
            img.sprite = TitleScreen.Round; img.type = Image.Type.Sliced; img.pixelsPerUnitMultiplier = 1f;
            var lip = b.gameObject.AddComponent<Shadow>();
            lip.effectDistance = new Vector2(0f, -7f);
            lip.useGraphicAlpha = true;
            var cb = b.colors;
            cb.normalColor = new Color(0.88f, 0.88f, 0.88f, 1f);
            cb.highlightedColor = Color.white; cb.selectedColor = Color.white;
            cb.pressedColor = new Color(0.75f, 0.75f, 0.75f, 1f); cb.colorMultiplier = 1f; cb.fadeDuration = 0.08f;
            b.colors = cb;
            foreach (var t in b.GetComponentsInChildren<TMP_Text>(true)) { t.fontStyle |= FontStyles.Bold; t.characterSpacing = Mathf.Max(t.characterSpacing, 2f); }
            var k = b.gameObject.AddComponent<Btn3D>();
            k.Img = img; k.Lip = lip;
        }

        public static void SkinField(TMP_InputField f)
        {
            if (f == null || f.GetComponent<Btn3D>() != null) return;
            var img = f.GetComponent<Image>();
            if (img == null) return;
            img.sprite = TitleScreen.Round; img.type = Image.Type.Sliced;
            img.color = new Color(1f, 1f, 1f, 0.14f);
            f.gameObject.AddComponent<Btn3D>().Img = null;   // marks it done
        }
    }

    /// <summary>A skinned button: its lip takes a darker shade of whatever colour the button is, it sinks onto the lip
    /// when pressed and grows a little on hover/select.</summary>
    public class Btn3D : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerEnterHandler, IPointerExitHandler, ISelectHandler, IDeselectHandler
    {
        public Image Img; public Shadow Lip;
        private bool _down, _over;
        private Vector2 _rest; private bool _sunk;
        private RectTransform _rt;

        private void Awake() { _rt = transform as RectTransform; }
        public void OnPointerDown(PointerEventData e) { _down = true; Sink(true); }
        public void OnPointerUp(PointerEventData e) { _down = false; Sink(false); }
        public void OnPointerEnter(PointerEventData e) { _over = true; }
        public void OnPointerExit(PointerEventData e) { _over = false; if (_down) { _down = false; Sink(false); } }
        public void OnSelect(BaseEventData e) { _over = true; }
        public void OnDeselect(BaseEventData e) { _over = false; }
        private void OnDisable() { if (_sunk) Sink(false); _over = false; _down = false; if (_rt != null) _rt.localScale = Vector3.one; }

        /// <summary>Drab grey/near-black buttons become Tag Game night-purple; coloured ones stay as they are.</summary>
        public static Color Brighten(Color c)
        {
            Color.RGBToHSV(c, out float h, out float s, out float v);
            if (s < 0.25f && v < 0.45f) return new Color(0.27f, 0.21f, 0.42f, c.a);
            return c;
        }

        private void Sink(bool down)
        {
            if (_rt == null || Lip == null) return;
            if (down && !_sunk) { _rest = _rt.anchoredPosition; _rt.anchoredPosition = _rest + new Vector2(0f, -5f); Lip.effectDistance = new Vector2(0f, -2f); _sunk = true; }
            else if (!down && _sunk) { _rt.anchoredPosition = _rest; Lip.effectDistance = new Vector2(0f, -7f); _sunk = false; }
        }

        private void Update()
        {
            if (Img == null || Lip == null) return;
            Color c = Img.color;
            Color want = Brighten(c);
            if (want != c) { Img.color = want; c = want; }   // menus that recolour their buttons (selected / not selected) stay on-theme
            Lip.effectColor = new Color(c.r * 0.42f, c.g * 0.42f, c.b * 0.42f, 1f);
            float s = _over && !_down ? 1.04f : 1f;
            _rt.localScale = Vector3.Lerp(_rt.localScale, new Vector3(s, s, 1f), 1f - Mathf.Exp(-20f * Time.unscaledDeltaTime));
        }
    }

    internal static class InstanceIdExt
    {
        /// <summary>A per-object key that doesn't use the deprecated instance id.</summary>
        public static int GetInstanceIdSafe(this Object o) => o.GetHashCode();
    }
}
