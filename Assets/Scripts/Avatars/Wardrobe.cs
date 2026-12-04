using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using TagGame.Gameplay;
using TagGame.UI;
using TagGame.VR;
using MG = TagGame.Multiplayer.MultiplayerGame;

namespace TagGame.Avatars
{
    /// <summary>
    /// The Wardrobe: a changing room with a mirror and racks of clothes. Tap/click anything on the racks to put it on
    /// (tap a hat, glasses or accessory you're wearing to take it off), or use the menu for your body, hair and colours.
    /// In VR, grab things with the grip button and hold them up to your body to put them on (hat to your head, glasses
    /// to your eyes, a top to your chest, bottoms to your waist, shoes down by your feet); let go anywhere else and
    /// they float back to the rack.
    /// Also puts your avatar on the player when the game starts.
    /// </summary>
    public class Wardrobe : MonoBehaviour
    {
        public static Wardrobe I { get; private set; }
        public static bool Open { get; private set; }

        private static readonly Vector3 RoomPos = new Vector3(0f, 600f, 0f);
        private const float HalfX = 4.5f, HalfZ = 3.6f, WallH = 3.2f;

        private PlayerController _player;
        private GameFlowUI _flow;
        private Material _base;
        private GameObject _room, _canvas;
        private Camera _mirrorCam;
        private RenderTexture _mirrorRT;
        private Vector3 _savedPos; private Quaternion _savedRot; private Vector3 _savedOffset;
        private FollowCamera _follow;
        private readonly List<WardrobeItem> _items = new List<WardrobeItem>();
        private readonly List<Action> _refresh = new List<Action>();
        private readonly Dictionary<Color, Material> _mats = new Dictionary<Color, Material>();

        // VR grabbing
        private readonly WardrobeItem[] _held = new WardrobeItem[2];
        private readonly bool[] _gripWas = new bool[2];

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoCreate()
        {
            if (FindFirstObjectByType<Wardrobe>() != null) return;
            if (FindFirstObjectByType<PlayerController>() == null) return;
            new GameObject("Wardrobe").AddComponent<Wardrobe>();
        }

        private void Awake() { I = this; }

        private IEnumerator Start()
        {
            yield return null;
            _player = FindFirstObjectByType<PlayerController>();
            _flow = FindFirstObjectByType<GameFlowUI>();
            if (_player == null) yield break;
            var pr = _player.GetComponent<Renderer>();
            _base = pr != null ? pr.sharedMaterial : null;
            HumanAvatar.AttachToPlayer(_player);
            if (_flow != null && _flow.StartPanel != null)
                MG.MakeButton(_flow.StartPanel.transform, "WARDROBE", new Vector2(1f, 1f), new Vector2(-30f, -30f), new Vector2(260f, 74f),
                    new Color(0.55f, 0.3f, 0.75f), OpenRoom, 32);
            AvatarData.Changed += RefreshAll;
        }

        private void OnDestroy() { AvatarData.Changed -= RefreshAll; }

        // ================================================================== open / close

        public void OpenRoom()
        {
            if (Open || _player == null) return;
            Open = true;
            _savedPos = _player.transform.position; _savedRot = _player.transform.rotation;
            if (_flow != null && _flow.StartPanel != null) _flow.StartPanel.SetActive(false);
            BuildRoom();
            BuildMenu();
            _player.ExitLobby();
            _player.TeleportTo(RoomPos + new Vector3(0f, 1.05f, 0.6f), Quaternion.identity);   // facing the mirror
            _player.Frozen = !VrRig.Active;   // in VR you can walk around the room; elsewhere you stand still and spin the camera
            _follow = FindFirstObjectByType<FollowCamera>();
            if (_follow != null) { _savedOffset = _follow.Offset; _follow.Offset = new Vector3(0f, 0.9f, -2.7f); }
            TagGame.Juice.GameAudio.Play("pickup", 0.6f, 0.8f);
            TagPopup.Show(VrRig.Active ? "Grab clothes with the grip and hold them up to your body to put them on" : "Tap clothes on the racks to put them on.  Drag to look around",
                new Color(0.6f, 0.35f, 0.85f));
        }

        public void CloseRoom()
        {
            if (!Open) return;
            Open = false;
            for (int i = 0; i < 2; i++) _held[i] = null;
            AvatarData.Save();
            if (_follow != null) _follow.Offset = _savedOffset;
            _player.Frozen = false;
            _player.TeleportTo(_savedPos, _savedRot);
            _player.EnterLobby();
            if (_canvas != null) Destroy(_canvas);
            if (_room != null) Destroy(_room);
            if (_mirrorRT != null) { _mirrorRT.Release(); Destroy(_mirrorRT); _mirrorRT = null; }
            foreach (var m in _mats.Values) if (m != null) Destroy(m);
            _mats.Clear(); _items.Clear(); _refresh.Clear();
            if (_flow != null && _flow.StartPanel != null) _flow.StartPanel.SetActive(true);
        }

        // ================================================================== the room

        private Material Mat(Color c, bool glow = false)
        {
            if (!glow && _mats.TryGetValue(c, out var m) && m != null) return m;
            m = _base != null ? new Material(_base) : new Material(Shader.Find("Universal Render Pipeline/Lit"));
            m.mainTexture = null; m.color = c;
            if (glow && m.HasProperty("_EmissionColor")) { m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", c * 1.5f); }
            if (!glow) _mats[c] = m;
            return m;
        }

        private GameObject Block(string name, Vector3 localPos, Vector3 size, Color c, bool collide = true, PrimitiveType t = PrimitiveType.Cube, Vector3? euler = null)
        {
            var g = GameObject.CreatePrimitive(t);
            g.name = name;
            g.transform.SetParent(_room.transform, false);
            g.transform.localPosition = localPos; g.transform.localScale = size;
            if (euler.HasValue) g.transform.localRotation = Quaternion.Euler(euler.Value);
            g.GetComponent<Renderer>().sharedMaterial = Mat(c);
            if (!collide) { var col = g.GetComponent<Collider>(); if (col != null) Destroy(col); }
            return g;
        }

        private void BuildRoom()
        {
            _room = new GameObject("WardrobeRoom");
            _room.transform.position = RoomPos;
            Color wall = new Color(0.86f, 0.8f, 0.74f), wood = new Color(0.45f, 0.3f, 0.2f), floor = new Color(0.55f, 0.4f, 0.3f), metal = new Color(0.75f, 0.75f, 0.78f);
            Block("Floor", new Vector3(0f, -0.1f, 0f), new Vector3(HalfX * 2f + 0.4f, 0.2f, HalfZ * 2f + 0.4f), floor);
            Block("Rug", new Vector3(0f, 0.005f, 0.6f), new Vector3(2.6f, 0.01f, 2.2f), new Color(0.55f, 0.18f, 0.25f), false);
            Block("WallN", new Vector3(0f, WallH * 0.5f, HalfZ + 0.1f), new Vector3(HalfX * 2f + 0.4f, WallH, 0.2f), wall);
            Block("WallS", new Vector3(0f, WallH * 0.5f, -HalfZ - 0.1f), new Vector3(HalfX * 2f + 0.4f, WallH, 0.2f), wall);
            Block("WallW", new Vector3(-HalfX - 0.1f, WallH * 0.5f, 0f), new Vector3(0.2f, WallH, HalfZ * 2f), wall);
            Block("WallE", new Vector3(HalfX + 0.1f, WallH * 0.5f, 0f), new Vector3(0.2f, WallH, HalfZ * 2f), wall);
            Block("Ceiling", new Vector3(0f, WallH + 0.1f, 0f), new Vector3(HalfX * 2f + 0.4f, 0.2f, HalfZ * 2f + 0.4f), new Color(0.95f, 0.93f, 0.9f), false);
            for (int i = 0; i < 4; i++)   // skirting boards
            {
                bool ns = i < 2; float s = i % 2 == 0 ? 1f : -1f;
                Block("Skirting", ns ? new Vector3(0f, 0.06f, s * (HalfZ - 0.01f)) : new Vector3(s * (HalfX - 0.01f), 0.06f, 0f),
                    ns ? new Vector3(HalfX * 2f, 0.12f, 0.03f) : new Vector3(0.03f, 0.12f, HalfZ * 2f), wood, false);
            }

            // lights
            for (int i = 0; i < 3; i++)
            {
                var lg = new GameObject("Light");
                lg.transform.SetParent(_room.transform, false);
                lg.transform.localPosition = new Vector3((i - 1) * 3f, WallH - 0.3f, i == 1 ? 0.5f : -0.5f);
                var l = lg.AddComponent<Light>();
                l.type = LightType.Point; l.range = 9f; l.intensity = i == 1 ? 2.2f : 1.6f; l.color = new Color(1f, 0.95f, 0.86f);
                l.shadows = LightShadows.None;
                Block("Lamp", lg.transform.localPosition + Vector3.up * 0.2f, new Vector3(0.5f, 0.06f, 0.5f), new Color(1f, 0.97f, 0.9f), false, PrimitiveType.Cylinder);
            }

            // mirror on the north wall (a camera looking out of the wall, flipped like a mirror)
            Block("MirrorFrame", new Vector3(0f, 1.55f, HalfZ - 0.02f), new Vector3(2.5f, 2.9f, 0.06f), wood, false);
            _mirrorRT = new RenderTexture(1024, 1180, 16) { name = "MirrorRT" };
            var mirror = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Destroy(mirror.GetComponent<Collider>());
            mirror.name = "Mirror";
            mirror.transform.SetParent(_room.transform, false);
            mirror.transform.localPosition = new Vector3(0f, 1.55f, HalfZ - 0.06f);
            mirror.transform.localScale = new Vector3(2.3f, 2.65f, 1f);
            var mm = _base != null ? new Material(_base) : new Material(Shader.Find("Universal Render Pipeline/Lit"));
            mm.mainTexture = _mirrorRT; mm.color = Color.white;
            mm.mainTextureScale = new Vector2(-1f, 1f); mm.mainTextureOffset = new Vector2(1f, 0f);
            if (mm.HasProperty("_EmissionColor"))
            {
                mm.EnableKeyword("_EMISSION"); mm.SetTexture("_EmissionMap", _mirrorRT); mm.SetColor("_EmissionColor", Color.white * 0.85f);
                mm.SetTextureScale("_EmissionMap", new Vector2(-1f, 1f)); mm.SetTextureOffset("_EmissionMap", new Vector2(1f, 0f));
            }
            if (mm.HasProperty("_Smoothness")) mm.SetFloat("_Smoothness", 0.9f);
            mirror.GetComponent<Renderer>().sharedMaterial = mm;
            _mats[new Color(0.123f, 0.456f, 0.789f)] = mm;   // so it's cleaned up with the rest
            var camGo = new GameObject("MirrorCamera");
            camGo.transform.SetParent(_room.transform, false);
            camGo.transform.localPosition = new Vector3(0f, 1.45f, HalfZ - 0.1f);
            camGo.transform.localRotation = Quaternion.Euler(4f, 180f, 0f);
            _mirrorCam = camGo.AddComponent<Camera>();
            _mirrorCam.targetTexture = _mirrorRT;
            _mirrorCam.fieldOfView = 62f; _mirrorCam.nearClipPlane = 0.1f; _mirrorCam.farClipPlane = 15f;
            _mirrorCam.stereoTargetEye = StereoTargetEyeMask.None;
            _mirrorCam.depth = -10f;

            // racks
            Block("RailW", new Vector3(-HalfX + 0.45f, 2.12f, 0f), new Vector3(0.04f, 3.2f, 0.04f), metal, false, PrimitiveType.Cylinder, new Vector3(90f, 0f, 0f));
            Block("RailE", new Vector3(HalfX - 0.45f, 1.72f, 0f), new Vector3(0.04f, 2.6f, 0.04f), metal, false, PrimitiveType.Cylinder, new Vector3(90f, 0f, 0f));
            Block("ShoeShelf", new Vector3(HalfX - 0.45f, 0.2f, 0f), new Vector3(0.7f, 0.05f, 5.2f), wood);
            Block("HatShelf", new Vector3(0f, 1.75f, -HalfZ + 0.3f), new Vector3(6.4f, 0.05f, 0.5f), wood);
            Block("GlassesShelf", new Vector3(0f, 1.3f, -HalfZ + 0.3f), new Vector3(6.4f, 0.05f, 0.5f), wood);
            Block("AccessoryRail", new Vector3(0f, 0.98f, -HalfZ + 0.3f), new Vector3(0.03f, 3.2f, 0.03f), metal, false, PrimitiveType.Cylinder, new Vector3(0f, 0f, 90f));

            var tops = Catalog.In(Slot.Top);
            for (int i = 0; i < tops.Count; i++) AddItem(tops[i], new Vector3(-HalfX + 0.45f, 1.72f, -2.5f + i * 1.0f), 90f, "Tops");
            var bots = Catalog.In(Slot.Bottoms);
            for (int i = 0; i < bots.Count; i++) AddItem(bots[i], new Vector3(HalfX - 0.45f, 1.18f, -2.1f + i * 1.15f), -90f, "Bottoms");
            var shoes = Catalog.In(Slot.Shoes);
            for (int i = 0; i < shoes.Count; i++) AddItem(shoes[i], new Vector3(HalfX - 0.45f, 0.23f, -2.1f + i * 1.15f), -90f, null);
            var hats = Catalog.In(Slot.Hat);
            for (int i = 0; i < hats.Count; i++) AddItem(hats[i], new Vector3(-2.75f + i * 1.1f, 1.78f, -HalfZ + 0.32f), 0f, null);
            var gl = Catalog.In(Slot.Glasses);
            for (int i = 0; i < gl.Count; i++) AddItem(gl[i], new Vector3(-1.1f + i * 1.1f, 1.33f, -HalfZ + 0.32f), 0f, null);
            var acc = Catalog.In(Slot.Accessory);
            for (int i = 0; i < acc.Count; i++) AddItem(acc[i], new Vector3(-2.4f + i * 1.2f, 0.98f, -HalfZ + 0.32f), 0f, null);
        }

        private void AddItem(Catalog.Item it, Vector3 localPos, float yaw, string sign)
        {
            var go = Clothes.DisplayModel(it.Slot, it.Id, Palette.Clothes[it.Color], _base);
            go.transform.SetParent(_room.transform, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            // a trigger box around it, for clicking and grabbing (a trigger so it never pushes you around)
            var rs = go.GetComponentsInChildren<Renderer>();
            if (rs.Length == 0) { Destroy(go); return; }
            var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
            var box = go.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.center = go.transform.InverseTransformPoint(b.center);
            Vector3 sz = go.transform.InverseTransformVector(b.size);
            box.size = new Vector3(Mathf.Abs(sz.x), Mathf.Abs(sz.y), Mathf.Abs(sz.z)) + Vector3.one * 0.05f;
            var wi = go.AddComponent<WardrobeItem>();
            wi.Item = it; wi.Home = go.transform.localPosition; wi.HomeRot = go.transform.localRotation;

            // its name underneath
            var lg = new GameObject("Label");
            lg.transform.SetParent(_room.transform, false);
            float below = b.min.y - RoomPos.y - 0.08f;
            lg.transform.localPosition = new Vector3(localPos.x, Mathf.Max(0.05f, below), localPos.z) + Quaternion.Euler(0f, yaw, 0f) * new Vector3(0f, 0f, 0.15f);
            lg.transform.localRotation = Quaternion.Euler(0f, yaw + 180f, 0f);
            var t = lg.AddComponent<TextMeshPro>();
            t.fontSize = 1.1f; t.alignment = TextAlignmentOptions.Center; t.textWrappingMode = TextWrappingModes.NoWrap;
            t.rectTransform.sizeDelta = new Vector2(1.2f, 0.2f);
            t.color = new Color(0.15f, 0.1f, 0.08f);
            wi.Label = t;
            _items.Add(wi);
            UpdateLabel(wi);
        }

        private static void UpdateLabel(WardrobeItem wi)
        {
            if (wi == null || wi.Label == null) return;
            bool worn = AvatarData.Current.Get(wi.Item.Slot) == wi.Item.Id;
            wi.Label.text = worn ? "<color=#1E9E4A>WEARING</color>\n" + wi.Item.Name : wi.Item.Name;
        }

        // ================================================================== putting things on

        /// <summary>Puts an item on (or takes it off if it's a hat, glasses or accessory you're already wearing).</summary>
        public static void Toggle(Catalog.Item it)
        {
            var d = AvatarData.Current;
            if (d.Get(it.Slot) == it.Id)
            {
                if (!Catalog.Optional(it.Slot)) return;
                d.Set(it.Slot, "");
                TagPopup.Show("Took off the " + it.Name, new Color(0.6f, 0.35f, 0.85f));
            }
            else
            {
                d.Set(it.Slot, it.Id);
                d.SetColor(it.Slot, it.Color);
                TagPopup.Show("Put on the " + it.Name + "!", new Color(0.6f, 0.35f, 0.85f));
            }
            TagGame.Juice.GameAudio.Play("pickup", 0.7f, 1.2f);
            AvatarData.Touch();
        }

        private void RefreshAll()
        {
            foreach (var wi in _items) UpdateLabel(wi);
            foreach (var r in _refresh) r();
            if (VrHand.Skin != null) VrHand.Skin.color = AvatarData.Current.SkinColor;
        }

        private void Update()
        {
            if (!Open) return;
            var kb = Keyboard.current;
            if (kb != null && kb.escapeKey.wasPressedThisFrame) { CloseRoom(); return; }
            if (VrRig.Active) { if (_player.Frozen) _player.Frozen = false; Grab(); }
            else ClickToWear();
            // the mirror shows the room from its side of the wall; in VR it follows your height
            if (_mirrorCam != null && VrRig.Active)
            {
                var p = _mirrorCam.transform.position;
                _mirrorCam.transform.position = new Vector3(p.x, Mathf.Clamp(VrRig.HeadPos.y - 0.15f, RoomPos.y + 0.9f, RoomPos.y + 2.2f), p.z);
            }
        }

        private void ClickToWear()
        {
            var cam = Camera.main;
            if (cam == null) return;
            Vector2? at = null;
            var mouse = Mouse.current;
            if (mouse != null && mouse.leftButton.wasReleasedThisFrame && _pressAt.HasValue && (mouse.position.ReadValue() - _pressAt.Value).magnitude < 12f) at = mouse.position.ReadValue();
            if (mouse != null && mouse.leftButton.wasPressedThisFrame) _pressAt = (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject()) ? (Vector2?)null : mouse.position.ReadValue();
            var ts = Touchscreen.current;
            if (ts != null)
            {
                var t = ts.primaryTouch;
                if (t.press.wasPressedThisFrame) _pressAt = (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject(t.touchId.ReadValue())) ? (Vector2?)null : t.position.ReadValue();
                if (t.press.wasReleasedThisFrame && _pressAt.HasValue && (t.position.ReadValue() - _pressAt.Value).magnitude < 20f) at = t.position.ReadValue();
            }
            if (!at.HasValue) return;
            _pressAt = null;
            var ray = cam.ScreenPointToRay(at.Value);
            var hits = Physics.RaycastAll(ray, 20f, ~0, QueryTriggerInteraction.Collide);
            float best = float.MaxValue; WardrobeItem hit = null;
            foreach (var h in hits)
            {
                var wi = h.collider.GetComponent<WardrobeItem>();
                if (wi != null && h.distance < best) { best = h.distance; hit = wi; }
            }
            if (hit != null) { Toggle(hit.Item); StartCoroutine(Bounce(hit.transform)); }
        }
        private Vector2? _pressAt;

        private IEnumerator Bounce(Transform t)
        {
            Vector3 s0 = Vector3.one;
            for (float k = 0f; k < 1f; k += Time.unscaledDeltaTime * 4f)
            {
                if (t == null) yield break;
                t.localScale = s0 * (1f + Mathf.Sin(k * Mathf.PI) * 0.2f);
                yield return null;
            }
            if (t != null) t.localScale = s0;
        }

        /// <summary>VR: squeeze the grip near an item to pick it up; let go near the right part of your body to wear it.</summary>
        private void Grab()
        {
            var av = HumanAvatar.Local;
            for (int h = 0; h < 2; h++)
            {
                bool grip = VrRig.Grip[h] > 0.6f;
                Vector3 hand = VrRig.Hands[h];
                if (grip && !_gripWas[h])
                {
                    WardrobeItem best = null; float bestD = 0.3f;
                    foreach (var wi in _items)
                    {
                        if (wi == null || wi == _held[1 - h]) continue;
                        var box = wi.GetComponent<BoxCollider>();
                        Vector3 cp = box != null ? box.ClosestPoint(hand) : wi.transform.position;
                        float d = Vector3.Distance(cp, hand);
                        if (d < bestD) { bestD = d; best = wi; }
                    }
                    if (best != null)
                    {
                        _held[h] = best;
                        best.Returning = false;
                        best.GrabOffset = Quaternion.Inverse(VrRig.HandRots[h]) * (best.transform.position - hand);
                        best.GrabRot = Quaternion.Inverse(VrRig.HandRots[h]) * best.transform.rotation;
                        TagGame.Juice.GameAudio.Play("pickup", 0.4f, 1.5f);
                    }
                }
                var held = _held[h];
                if (held != null && grip)
                {
                    held.transform.SetPositionAndRotation(hand + VrRig.HandRots[h] * held.GrabOffset, VrRig.HandRots[h] * held.GrabRot);
                    // glow the label when you're holding it in the right place
                    bool close = av != null && Near(av, held);
                    held.Label.color = close ? new Color(0.1f, 0.6f, 0.25f) : new Color(0.15f, 0.1f, 0.08f);
                }
                if (held != null && !grip)
                {
                    if (av != null && Near(av, held))
                    {
                        if (AvatarData.Current.Get(held.Item.Slot) != held.Item.Id) Toggle(held.Item);
                        else if (Catalog.Optional(held.Item.Slot)) Toggle(held.Item);
                    }
                    held.Label.color = new Color(0.15f, 0.1f, 0.08f);
                    held.Returning = true;
                    _held[h] = null;
                }
                _gripWas[h] = grip;
            }
            // dropped things float back to the rack
            foreach (var wi in _items)
            {
                if (wi == null || !wi.Returning) continue;
                float k = 1f - Mathf.Exp(-6f * Time.deltaTime);
                wi.transform.localPosition = Vector3.Lerp(wi.transform.localPosition, wi.Home, k);
                wi.transform.localRotation = Quaternion.Slerp(wi.transform.localRotation, wi.HomeRot, k);
                if ((wi.transform.localPosition - wi.Home).sqrMagnitude < 0.0001f) { wi.transform.localPosition = wi.Home; wi.transform.localRotation = wi.HomeRot; wi.Returning = false; }
            }
        }

        private static bool Near(HumanAvatar av, WardrobeItem wi)
        {
            Vector3 p = wi.transform.position;
            var s = wi.Item.Slot;
            if (s == Slot.Shoes)   // anywhere down by your legs
            {
                Vector3 f = av.SlotPoint(Slot.Shoes);
                Vector3 d = p - f; d.y = 0f;
                return d.magnitude < 0.5f && p.y < av.Hips.position.y;
            }
            float r = s == Slot.Glasses ? 0.25f : (s == Slot.Hat ? 0.3f : 0.4f);
            if (s == Slot.Accessory) return Vector3.Distance(p, av.Chest.position) < 0.5f || Vector3.Distance(p, av.LHand.position) < 0.25f || Vector3.Distance(p, av.Neck.position) < 0.3f;
            return Vector3.Distance(p, av.SlotPoint(s)) < r;
        }

        // ================================================================== the menu

        private void BuildMenu()
        {
            _canvas = new GameObject("WardrobeCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            var c = _canvas.GetComponent<Canvas>();
            c.renderMode = RenderMode.ScreenSpaceOverlay; c.sortingOrder = 40;
            var cs = _canvas.GetComponent<CanvasScaler>();
            cs.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; cs.referenceResolution = new Vector2(1920f, 1080f); cs.matchWidthOrHeight = 0.5f;

            var panel = new GameObject("Panel", typeof(RectTransform), typeof(Image));
            panel.transform.SetParent(_canvas.transform, false);
            var prt = (RectTransform)panel.transform;
            prt.anchorMin = new Vector2(0f, 0f); prt.anchorMax = new Vector2(0f, 1f); prt.pivot = new Vector2(0f, 0.5f);
            prt.anchoredPosition = new Vector2(20f, 0f); prt.sizeDelta = new Vector2(700f, -40f);
            panel.GetComponent<Image>().color = new Color(0.08f, 0.06f, 0.12f, 0.82f);
            var p = panel.transform;
            var TL = new Vector2(0f, 1f);
            var title = MG.MakeText(p, "WARDROBE", 48, new Vector2(0.5f, 1f), new Vector2(0f, -20f), new Vector2(660f, 64f));
            title.color = new Color(0.85f, 0.65f, 1f);

            var d = AvatarData.Current;
            float y = -100f;
            Header(p, "YOUR BODY", ref y);
            Row(p, ref y, "Skin", () => Palette.SkinNames[d.Skin], k => d.Skin = Wrap(d.Skin + k, Palette.Skin.Length), () => d.SkinColor, null);
            Row(p, ref y, "Hair", () => Palette.HairNames[Mathf.Clamp(d.Hair, 0, Palette.HairNames.Length - 1)], k => d.Hair = Wrap(d.Hair + k, Palette.HairNames.Length), null, null);
            Row(p, ref y, "Hair colour", () => Palette.HairColorNames[d.HairColor], k => d.HairColor = Wrap(d.HairColor + k, Palette.Hair.Length), () => d.HairTint, null);
            Row(p, ref y, "Height", () => Mathf.RoundToInt(175f * d.Height) + " cm", k => d.Height = Mathf.Clamp(d.Height + k * 0.03f, 0.85f, 1.12f), null, null);
            Row(p, ref y, "Build", () => Palette.BuildNames[Mathf.Clamp(d.Build, 0, 2)], k => d.Build = Wrap(d.Build + k, 3), null, null);
            y -= 10f;
            Header(p, "CLOTHES  <size=20>(or tap them on the racks)</size>", ref y);
            foreach (Slot s in Enum.GetValues(typeof(Slot)))
            {
                Slot slot = s;
                Row(p, ref y, Catalog.SlotNames[(int)slot], () => Catalog.NameOf(d.Get(slot)), k => StepItem(slot, k),
                    slot == Slot.Glasses ? (Func<Color>)null : () => d.ClothColor(slot),
                    slot == Slot.Glasses ? (Action)null : () => d.SetColor(slot, d.GetColor(slot) + 1));
            }
            MG.MakeButton(p, "DONE", new Vector2(0.5f, 0f), new Vector2(0f, 24f), new Vector2(300f, 76f), new Color(0.2f, 0.65f, 0.35f), CloseRoom, 36);
            RefreshAll();
        }

        private static int Wrap(int v, int n) => ((v % n) + n) % n;

        private static void StepItem(Slot slot, int k)
        {
            var d = AvatarData.Current;
            var ids = new List<string>();
            if (Catalog.Optional(slot)) ids.Add("");
            foreach (var it in Catalog.In(slot)) ids.Add(it.Id);
            int i = Mathf.Max(0, ids.IndexOf(d.Get(slot)));
            string next = ids[Wrap(i + k, ids.Count)];
            d.Set(slot, next);
            var item = Catalog.Find(next);
            if (item != null) d.SetColor(slot, item.Color);
        }

        private void Header(Transform p, string text, ref float y)
        {
            var t = MG.MakeText(p, text, 26, new Vector2(0f, 1f), new Vector2(30f, y), new Vector2(640f, 36f));
            t.alignment = TextAlignmentOptions.Left;
            t.color = new Color(1f, 0.85f, 0.4f);
            y -= 44f;
        }

        private void Row(Transform p, ref float y, string label, Func<string> value, Action<int> step, Func<Color> swatch, Action recolor)
        {
            var TL = new Vector2(0f, 1f);
            var l = MG.MakeText(p, label, 26, TL, new Vector2(30f, y), new Vector2(170f, 54f));
            l.alignment = TextAlignmentOptions.Left;
            MG.MakeButton(p, "<", TL, new Vector2(200f, y), new Vector2(60f, 54f), new Color(0.25f, 0.22f, 0.35f), () => { step(-1); AvatarData.Touch(); }, 30);
            var v = MG.MakeText(p, "", 26, TL, new Vector2(266f, y), new Vector2(250f, 54f));
            MG.MakeButton(p, ">", TL, new Vector2(522f, y), new Vector2(60f, 54f), new Color(0.25f, 0.22f, 0.35f), () => { step(1); AvatarData.Touch(); }, 30);
            Image sw = null;
            if (swatch != null)
            {
                var b = MG.MakeButton(p, "", TL, new Vector2(598f, y), new Vector2(60f, 54f), Color.white, () => { recolor?.Invoke(); AvatarData.Touch(); }, 20);
                sw = b.GetComponent<Image>();
                if (recolor == null) b.interactable = false;
            }
            _refresh.Add(() => { if (v != null) v.text = value(); if (sw != null) sw.color = swatch(); });
            y -= 62f;
        }
    }

    /// <summary>Something on a wardrobe rack.</summary>
    public class WardrobeItem : MonoBehaviour
    {
        public Catalog.Item Item;
        public Vector3 Home; public Quaternion HomeRot;
        public Vector3 GrabOffset; public Quaternion GrabRot;
        public bool Returning;
        public TextMeshPro Label;
    }
}
