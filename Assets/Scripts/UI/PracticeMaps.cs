using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using TagGame.Maps;

namespace TagGame.UI
{
    /// <summary>
    /// "Choose a practice map": opened by PLAY on the title screen. Three big 3D cards with a little picture of each map,
    /// how big it is and how many tigers you'll face; pick one and the round starts. BACK (or Esc) goes back.
    /// </summary>
    public class PracticeMaps : MonoBehaviour
    {
        private GameFlowUI _flow;
        private GameObject _screen;
        private readonly TMP_Text[] _badges = new TMP_Text[3];

        public static PracticeMaps Open(GameFlowUI flow)
        {
            var pm = FindFirstObjectByType<PracticeMaps>();
            if (pm == null) pm = new GameObject("PracticeMaps").AddComponent<PracticeMaps>();
            pm._flow = flow;
            pm.Show();
            return pm;
        }

        private void Show()
        {
            if (_flow == null || _flow.StartPanel == null) return;
            if (_screen == null) Build();
            _flow.StartPanel.SetActive(false);
            _screen.SetActive(true);
            for (int i = 0; i < _badges.Length; i++)
                if (_badges[i] != null) _badges[i].transform.parent.gameObject.SetActive(MapManager.I != null && MapManager.I.Selected == i);
            var first = _screen.GetComponentInChildren<Button>();
            int sel = MapManager.I != null ? MapManager.I.Selected : 0;
            var cards = _screen.transform.Find("Cards");
            if (cards != null && sel < cards.childCount) first = cards.GetChild(sel).GetComponentInChildren<Button>();
            if (first != null && UnityEngine.EventSystems.EventSystem.current != null) UnityEngine.EventSystems.EventSystem.current.SetSelectedGameObject(first.gameObject);
        }

        private void Back()
        {
            _screen.SetActive(false);
            _flow.StartPanel.SetActive(true);
        }

        private void Pick(int id)
        {
            if (MapManager.I != null) MapManager.I.Select(id);
            _screen.SetActive(false);
            TagGame.Juice.GameAudio.Play("pickup", 0.6f, 1.1f);
            _flow.StartPractice();
        }

        private void Update()
        {
            if (_screen == null || !_screen.activeSelf) return;
            var kb = Keyboard.current; var pad = Gamepad.current;
            if ((kb != null && kb.escapeKey.wasPressedThisFrame) || (pad != null && pad.buttonEast.wasPressedThisFrame)) Back();
        }

        // ================================================================== building

        private void Build()
        {
            var parent = _flow.StartPanel.transform.parent;
            _screen = new GameObject("PracticeMaps", typeof(RectTransform), typeof(Image));
            _screen.transform.SetParent(parent, false);
            var rt = (RectTransform)_screen.transform;
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero;
            _screen.GetComponent<Image>().color = new Color(0.04f, 0.03f, 0.1f, 1f);
            MenuSkin.Background(rt, 0.98f, true);

            var title = Text(rt, "CHOOSE A <color=#2EE6D6>PRACTICE</color> <color=#E04BFF>MAP</color>", 72, new Vector2(0.5f, 1f), new Vector2(0f, -70f), new Vector2(1600f, 100f));
            var sub = Text(rt, "You against the tigers. Touch one while you're IT to pass it on, and stay safe as long as you can.", 28, new Vector2(0.5f, 1f), new Vector2(0f, -165f), new Vector2(1600f, 40f));
            sub.color = new Color(1f, 1f, 1f, 0.75f); sub.fontStyle = FontStyles.Normal;

            var cards = new GameObject("Cards", typeof(RectTransform)).transform as RectTransform;
            cards.SetParent(rt, false);
            cards.anchorMin = cards.anchorMax = new Vector2(0.5f, 0.5f); cards.sizeDelta = new Vector2(1600f, 600f); cards.anchoredPosition = new Vector2(0f, -30f);
            Color[] accent = { TitleScreen.Yellow, TitleScreen.Cyan, TitleScreen.Magenta };
            string[] size = { "SMALL", "HUGE", "HUGE" };
            for (int i = 0; i < MapManager.Names.Length && i < 3; i++) Card(cards, i, accent[i], size[i]);

            // back
            var back = TagGame.Multiplayer.MultiplayerGame.MakeButton(rt, "BACK", new Vector2(0f, 0f), new Vector2(60f, 50f), new Vector2(220f, 76f), new Color(0.27f, 0.21f, 0.42f), Back, 32);
            var brt = (RectTransform)back.transform; brt.pivot = new Vector2(0f, 0f);
            MenuSkin.SkinButton(back);
            var hint = Text(rt, "Esc / B to go back", 22, new Vector2(1f, 0f), new Vector2(-60f, 70f), new Vector2(500f, 34f));
            hint.alignment = TextAlignmentOptions.Right; hint.color = new Color(1f, 1f, 1f, 0.5f); hint.fontStyle = FontStyles.Normal;
            ((RectTransform)hint.transform).pivot = new Vector2(1f, 0f);
        }

        private void Card(RectTransform parent, int id, Color accent, string size)
        {
            float w = 480f, h = 560f;
            var holder = new GameObject("Card" + id, typeof(RectTransform)).transform as RectTransform;
            holder.SetParent(parent, false);
            holder.anchorMin = holder.anchorMax = new Vector2(0.5f, 0.5f);
            holder.sizeDelta = new Vector2(w, h);
            holder.anchoredPosition = new Vector2((id - 1) * (w + 50f), 0f);

            // the card is one big 3D button
            var go = new GameObject("Pick", typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(holder, false);
            var r = (RectTransform)go.transform; r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = r.offsetMax = Vector2.zero;
            var img = go.GetComponent<Image>(); img.color = new Color(0.16f, 0.12f, 0.27f, 1f);
            var btn = go.GetComponent<Button>(); btn.targetGraphic = img;
            int pick = id; btn.onClick.AddListener(() => Pick(pick));

            // picture
            var pic = Box(r, "Picture", new Vector2(0.5f, 1f), new Vector2(0f, -18f), new Vector2(w - 36f, 300f), new Color(0.55f, 0.78f, 0.98f));
            pic.GetComponent<Image>().sprite = TitleScreen.Round; pic.GetComponent<Image>().type = Image.Type.Sliced;
            pic.gameObject.AddComponent<RectMask2D>();
            Art(pic, id, accent);

            var name = Text(r, MapManager.Names[id].ToUpperInvariant(), 56, new Vector2(0.5f, 1f), new Vector2(0f, -335f), new Vector2(w - 40f, 70f));
            name.color = accent;
            var blurb = Text(r, MapManager.Blurbs[id], 26, new Vector2(0.5f, 1f), new Vector2(0f, -405f), new Vector2(w - 40f, 36f));
            blurb.fontStyle = FontStyles.Normal; blurb.color = new Color(1f, 1f, 1f, 0.8f);
            int tigers = MapManager.PracticeTaggers != null && id < MapManager.PracticeTaggers.Length ? MapManager.PracticeTaggers[id] : 6;
            Chip(r, size, new Vector2(-95f, 40f), accent);
            Chip(r, tigers + " TIGERS", new Vector2(95f, 40f), TitleScreen.Pink);

            // "last played" badge
            var badge = Box(holder, "Badge", new Vector2(0.5f, 1f), new Vector2(0f, 22f), new Vector2(220f, 44f), TitleScreen.Yellow);
            badge.GetComponent<Image>().sprite = TitleScreen.Round; badge.GetComponent<Image>().type = Image.Type.Sliced;
            _badges[id] = Text(badge, "LAST PLAYED", 22, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(220f, 44f));
            _badges[id].color = new Color(0.1f, 0.06f, 0.18f);

            MenuSkin.SkinButton(btn);
        }

        /// <summary>A little picture of each map, made of shapes.</summary>
        private static void Art(RectTransform pic, int id, Color accent)
        {
            Color ground = new Color(0.35f, 0.65f, 0.32f);
            switch (id)
            {
                case 0: // Arena: a round walled pitch with people
                    Box(pic, "Ground", new Vector2(0.5f, 0f), new Vector2(0f, 0f), new Vector2(500f, 110f), ground);
                    var ring = Box(pic, "Ring", new Vector2(0.5f, 0f), new Vector2(0f, 20f), new Vector2(380f, 120f), new Color(0.85f, 0.8f, 0.72f));
                    Round(ring);
                    var pitch = Box(pic, "Pitch", new Vector2(0.5f, 0f), new Vector2(0f, 32f), new Vector2(330f, 96f), new Color(0.4f, 0.75f, 0.38f));
                    Round(pitch);
                    for (int i = 0; i < 6; i++) Person(pic, new Vector2(-120f + i * 48f, 60f + (i % 2) * 22f), i == 2 ? new Color(1f, 0.2f, 0.2f) : new Color(1f, 0.55f, 0.1f));
                    Sun(pic);
                    break;
                case 1: // School: a big building with rows of windows
                    Box(pic, "Ground", new Vector2(0.5f, 0f), new Vector2(0f, 0f), new Vector2(500f, 70f), ground);
                    var school = Box(pic, "School", new Vector2(0.5f, 0f), new Vector2(0f, 60f), new Vector2(330f, 160f), new Color(0.85f, 0.45f, 0.35f));
                    Box(pic, "Roof", new Vector2(0.5f, 0f), new Vector2(0f, 214f), new Vector2(350f, 18f), new Color(0.45f, 0.25f, 0.22f));
                    for (int y = 0; y < 3; y++) for (int x = 0; x < 6; x++)
                        Box(school, "Win", new Vector2(0f, 0f), new Vector2(22f + x * 52f, 22f + y * 44f), new Vector2(30f, 26f), new Color(0.75f, 0.9f, 1f));
                    Box(school, "Door", new Vector2(0.5f, 0f), Vector2.zero, new Vector2(44f, 52f), new Color(0.35f, 0.2f, 0.15f));
                    Box(pic, "Pole", new Vector2(0.5f, 0f), new Vector2(120f, 232f), new Vector2(4f, 50f), Color.white);
                    Box(pic, "Flag", new Vector2(0.5f, 0f), new Vector2(140f, 262f), new Vector2(36f, 20f), accent);
                    Sun(pic);
                    break;
                default: // City: a night skyline with lit windows
                    pic.GetComponent<Image>().color = new Color(0.12f, 0.1f, 0.3f);
                    Box(pic, "Moon", new Vector2(1f, 1f), new Vector2(-70f, -40f), new Vector2(46f, 46f), new Color(1f, 0.96f, 0.8f)).GetComponent<Image>().sprite = TitleScreen.Soft;
                    var rnd = new System.Random(3);
                    for (int i = 0; i < 9; i++)
                    {
                        float bh = 90f + (float)rnd.NextDouble() * 160f, bw = 44f + (float)rnd.NextDouble() * 20f;
                        var b = Box(pic, "Tower", new Vector2(0f, 0f), new Vector2(8f + i * 50f, 0f), new Vector2(bw, bh), new Color(0.2f + i % 3 * 0.04f, 0.18f, 0.35f));
                        ((RectTransform)b).pivot = new Vector2(0f, 0f);
                        for (int y = 0; y < (int)(bh / 26f) - 1; y++) for (int x = 0; x < 2; x++)
                            if (rnd.Next(3) != 0) Box(b, "Lit", new Vector2(0f, 0f), new Vector2(9f + x * 18f, 12f + y * 26f), new Vector2(10f, 12f), new Color(1f, 0.85f, 0.4f));
                    }
                    Box(pic, "Road", new Vector2(0.5f, 0f), Vector2.zero, new Vector2(500f, 16f), new Color(0.15f, 0.15f, 0.18f));
                    break;
            }
        }

        private static void Sun(RectTransform pic)
        {
            var s = Box(pic, "Sun", new Vector2(1f, 1f), new Vector2(-60f, -50f), new Vector2(90f, 90f), new Color(1f, 0.9f, 0.5f, 0.9f));
            s.GetComponent<Image>().sprite = TitleScreen.Soft;
        }

        private static void Person(RectTransform pic, Vector2 pos, Color shirt)
        {
            var body = Box(pic, "Body", new Vector2(0.5f, 0f), pos, new Vector2(16f, 26f), shirt); Round(body);
            var head = Box(pic, "Head", new Vector2(0.5f, 0f), pos + new Vector2(0f, 26f), new Vector2(14f, 14f), new Color(0.93f, 0.76f, 0.63f)); Round(head);
        }

        private static void Round(RectTransform r) { var i = r.GetComponent<Image>(); i.sprite = TitleScreen.Round; i.type = Image.Type.Sliced; i.pixelsPerUnitMultiplier = 3f; }

        private static void Chip(RectTransform parent, string text, Vector2 pos, Color c)
        {
            var chip = Box(parent, "Chip", new Vector2(0.5f, 0f), pos, new Vector2(170f, 46f), new Color(c.r, c.g, c.b, 0.22f));
            Round(chip); chip.GetComponent<Image>().pixelsPerUnitMultiplier = 1f;
            var t = Text(chip, text, 22, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(170f, 46f));
            t.color = c;
        }

        private static RectTransform Box(Transform parent, string name, Vector2 anchor, Vector2 pos, Vector2 size, Color c)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var r = (RectTransform)go.transform;
            r.anchorMin = r.anchorMax = anchor; r.pivot = new Vector2(anchor.x == 0f ? 0f : (anchor.x == 1f ? 1f : 0.5f), anchor.y == 0f ? 0f : (anchor.y == 1f ? 1f : 0.5f));
            r.anchoredPosition = pos; r.sizeDelta = size;
            var i = go.GetComponent<Image>(); i.color = c; i.raycastTarget = false;
            return r;
        }

        private static TMP_Text Text(Transform parent, string s, float size, Vector2 anchor, Vector2 pos, Vector2 dim)
        {
            var go = new GameObject("Text", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var r = (RectTransform)go.transform;
            r.anchorMin = r.anchorMax = r.pivot = anchor;
            r.anchoredPosition = pos; r.sizeDelta = dim;
            var t = go.AddComponent<TextMeshProUGUI>();
            t.text = s; t.fontSize = size; t.alignment = TextAlignmentOptions.Center; t.color = Color.white;
            t.fontStyle = FontStyles.Bold; t.raycastTarget = false; t.richText = true; t.textWrappingMode = TextWrappingModes.NoWrap;
            return t;
        }
    }
}
