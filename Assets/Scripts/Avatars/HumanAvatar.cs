using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using TagGame.Gameplay;
using TagGame.VR;

namespace TagGame.Avatars
{
    /// <summary>
    /// Your character: a human body with a skeleton laid out like a Unity humanoid (hips, spine, chest, neck, head,
    /// shoulders, arms, hands, legs, feet), so a realistic model can be swapped in later on the same bones.
    /// Clothes and accessories hang off the bones. In VR your arms reach for your real hands, your head turns with
    /// your headset and your body faces where you look; on phones, TVs and PCs the arms and legs swing as you run,
    /// and your arm reaches out when you tag someone.
    /// </summary>
    public class HumanAvatar : MonoBehaviour
    {
        /// <summary>The local player's avatar.</summary>
        public static HumanAvatar Local { get; private set; }

        // bones
        public Transform Hips, Chest, Neck, Head, LShoulder, RShoulder, LUpperArm, RUpperArm, LLowerArm, RLowerArm, LHand, RHand,
                         LUpperLeg, RUpperLeg, LLowerLeg, RLowerLeg, LFoot, RFoot;

        private const float UpperArm = 0.29f, LowerArm = 0.26f, UpperLeg = 0.43f, LowerLeg = 0.40f, HipHeight = 0.93f;

        /// <summary>What a body part is, for baking crowds (each kind gets its own colour) and recolouring tops.</summary>
        public enum Cat { Skin, Top, Legs, Hair, Eyes, Extra }
        /// <summary>The kind of part being built right now.</summary>
        public Cat CurrentCat = Cat.Skin;
        /// <summary>How round the parts are (sides around); the crowd bake uses fewer.</summary>
        public int Sides = 12;
        private struct PartInfo { public Renderer R; public Cat C; public Color Col; }
        private readonly List<PartInfo> _parts = new List<PartInfo>();

        private static Material _base;
        private static readonly Dictionary<Color, Material> _mats = new Dictionary<Color, Material>();
        private AvatarData _data;
        /// <summary>The look this body wears: yours for the local player, its own for everyone else.</summary>
        public AvatarData Data => _isLocal ? AvatarData.Current : (_data ?? (_data = new AvatarData()));
        private Renderer _capsule;           // the old body: others' tops follow its colour (player colours, IT red)
        private bool _followAlways;
        private Color _capColor = new Color(-1f, 0f, 0f), _topNow;
        private float _colorCheckAt;
        private Renderer _visProbe;
        private readonly List<Renderer> _headParts = new List<Renderer>();   // hidden from your own eyes in VR
        private readonly List<Renderer> _handParts = new List<Renderer>();   // VR draws its own finger hands
        private Transform _model;
        public List<Renderer> HeadGroup => _headParts;
        private PlayerController _pc;
        private bool _isLocal;
        private Vector3 _lastPos;
        private float _phase, _speed, _reachT = -10f, _bodyYaw, _vrMode = -1f;
        private Vector3 _reachAt;

        /// <summary>Puts a human body on the player (the capsule stays as the physics body but stops drawing).</summary>
        public static HumanAvatar AttachToPlayer(PlayerController pc)
        {
            var existing = pc.GetComponentInChildren<HumanAvatar>();
            if (existing != null) return existing;
            var go = new GameObject("Avatar");
            go.transform.SetParent(pc.transform, false);
            var a = go.AddComponent<HumanAvatar>();
            a._pc = pc; a._isLocal = true; Local = a;
            var r = pc.GetComponent<Renderer>();
            if (_base == null && r != null) _base = r.sharedMaterial;
            // stop drawing the capsule and its cartoon face (forceRenderingOff survives other scripts toggling .enabled)
            if (r != null) r.forceRenderingOff = true;
            HideFace(pc.transform);
            a.Rebuild();
            return a;
        }

        /// <summary>
        /// The same human body on anyone else (bots, other players online, people you spectate): their capsule stops
        /// drawing, and their top takes the capsule's colour (so player colours and IT red still show).
        /// Pass their saved look if you have it; otherwise they get a random one that's always the same for that name.
        /// </summary>
        public static HumanAvatar AttachToOther(GameObject root, string seed, string lookJson = null)
        {
            if (root.GetComponent<PlayerController>() != null) return AttachToPlayer(root.GetComponent<PlayerController>());
            var existing = root.GetComponentInChildren<HumanAvatar>();
            if (existing != null) { if (!string.IsNullOrEmpty(lookJson)) existing.SetLook(lookJson); return existing; }
            var go = new GameObject("Avatar");
            go.layer = root.layer;
            go.transform.SetParent(root.transform, false);
            var a = go.AddComponent<HumanAvatar>();
            var r = root.GetComponent<Renderer>();
            if (_base == null && r != null) _base = r.sharedMaterial;
            a._capsule = r;
            if (r != null) r.forceRenderingOff = true;
            HideFace(root.transform);
            a._data = AvatarData.RandomFor(seed);
            a._followAlways = true;
            if (!string.IsNullOrEmpty(lookJson)) a.SetLook(lookJson); else a.Rebuild();
            return a;
        }

        /// <summary>Puts this person in their own saved clothes (sent by the server for players online).</summary>
        public void SetLook(string json)
        {
            if (_isLocal || string.IsNullOrEmpty(json)) return;
            if (_lookJson == json && _model != null) return;
            AvatarData d = null;
            try { d = JsonUtility.FromJson<AvatarData>(json); } catch (System.Exception) { }
            if (d == null) return;
            _lookJson = json; _data = d; _followAlways = false;
            _capColor = new Color(-1f, 0f, 0f);
            Rebuild();
        }
        private string _lookJson;

        private static void HideFace(Transform root)
        {
            foreach (Transform c in root)
            {
                string n = c.name;
                if (n.StartsWith("Eye") || n.StartsWith("Pupil") || n == "Mouth")
                    foreach (var cr in c.GetComponentsInChildren<Renderer>()) cr.forceRenderingOff = true;
            }
        }

        /// <summary>A loose body that isn't anyone (used to bake the crowd meshes).</summary>
        public static HumanAvatar MakeLoose(AvatarData look, int sides, Material baseMat)
        {
            if (_base == null) _base = baseMat;
            var go = new GameObject("LooseAvatar");
            var a = go.AddComponent<HumanAvatar>();
            a._data = look; a.Sides = sides;
            a.Rebuild();
            return a;
        }

        /// <summary>The parts of one kind (for baking).</summary>
        public IEnumerable<Renderer> PartsOf(Cat c) { foreach (var p in _parts) if (p.C == c && p.R != null) yield return p.R; }

        /// <summary>Your arm reaches out towards someone you just tagged.</summary>
        public static void LocalReach(Vector3 at)
        {
            if (Local == null) return;
            Local._reachT = Time.time; Local._reachAt = at;
        }

        private void OnEnable() { AvatarData.Changed += OnLookChanged; }
        private void OnDisable() { AvatarData.Changed -= OnLookChanged; }
        private void OnLookChanged() { if (_isLocal) Rebuild(); }
        private void OnDestroy() { if (Local == this) Local = null; }

        // ================================================================== building

        private static Material Mat(Color c)
        {
            if (_mats.TryGetValue(c, out var m) && m != null) return m;
            m = _base != null ? new Material(_base) : new Material(Shader.Find("Universal Render Pipeline/Lit"));
            m.mainTexture = null;
            m.color = c;
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.25f);
            if (m.HasProperty("_EmissionColor")) { m.SetColor("_EmissionColor", Color.black); m.DisableKeyword("_EMISSION"); }
            _mats[c] = m;
            return m;
        }

        /// <summary>A rounded part (capsule) or box/sphere/cylinder hung on a bone.</summary>
        public Transform Part(Transform bone, PrimitiveType type, Vector3 localPos, Vector3 scale, Color c, Vector3? euler = null, List<Renderer> group = null)
        {
            var g = new GameObject(type.ToString(), typeof(MeshFilter), typeof(MeshRenderer));
            g.GetComponent<MeshFilter>().sharedMesh = LowPoly.Get(type, type == PrimitiveType.Sphere ? Sides + 2 : Sides);
            g.layer = gameObject.layer;
            g.transform.SetParent(bone, false);
            g.transform.localPosition = localPos;
            g.transform.localScale = scale;
            if (euler.HasValue) g.transform.localRotation = Quaternion.Euler(euler.Value);
            var r = g.GetComponent<Renderer>();
            r.sharedMaterial = Mat(c);
            r.shadowCastingMode = ShadowCastingMode.On;
            group?.Add(r);
            _parts.Add(new PartInfo { R = r, C = CurrentCat, Col = c });
            return g.transform;
        }

        /// <summary>A capsule running down a bone (bones point down -Y) from 'from' to 'to' metres along it.</summary>
        public Transform Limb(Transform bone, float length, float radiusTop, float radiusBottom, Color c, List<Renderer> group = null, float start = 0f)
        {
            float r = (radiusTop + radiusBottom) * 0.5f;
            float len = Mathf.Max(length - start, r * 2f);
            return Part(bone, PrimitiveType.Capsule, new Vector3(0f, -start - len * 0.5f, 0f), new Vector3(r * 2f, len * 0.5f, r * 2f * (radiusTop / Mathf.Max(0.01f, r)) * 0.92f), c, null, group);
        }

        private Transform Bone(string name, Transform parent, Vector3 localPos)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.localPosition = localPos;
            return t;
        }

        public void Rebuild()
        {
            var d = Data;
            if (_model != null) DestroyImmediate(_model.gameObject);
            _headParts.Clear(); _handParts.Clear(); _parts.Clear();
            CurrentCat = Cat.Skin;
            _vrMode = -1f;

            // place the feet at the bottom of the player's capsule
            var cc = _pc != null ? _pc.Controller : null;
            float feet = cc != null ? cc.center.y - cc.height * 0.5f : (_pc != null ? -1f : 0f);
            transform.localPosition = new Vector3(0f, feet, 0f);
            float h = Mathf.Clamp(d.Height, 0.85f, 1.12f);
            transform.localScale = Vector3.one * h;

            _model = new GameObject("Skeleton").transform;
            _model.SetParent(transform, false);
            float w = d.Build == 0 ? 0.88f : (d.Build == 2 ? 1.14f : 1f);   // body width
            Color skin = d.SkinColor;

            // ---------------- skeleton
            Hips = Bone("Hips", _model, new Vector3(0f, HipHeight, 0f));
            var spine = Bone("Spine", Hips, new Vector3(0f, 0.12f, 0f));
            Chest = Bone("Chest", spine, new Vector3(0f, 0.17f, 0f));
            Neck = Bone("Neck", Chest, new Vector3(0f, 0.22f, 0f));
            Head = Bone("Head", Neck, new Vector3(0f, 0.09f, 0.01f));
            LShoulder = Bone("LeftShoulder", Chest, new Vector3(-0.07f * w, 0.17f, 0f));
            RShoulder = Bone("RightShoulder", Chest, new Vector3(0.07f * w, 0.17f, 0f));
            LUpperArm = Bone("LeftUpperArm", LShoulder, new Vector3(-0.12f * w, 0f, 0f));
            RUpperArm = Bone("RightUpperArm", RShoulder, new Vector3(0.12f * w, 0f, 0f));
            LLowerArm = Bone("LeftLowerArm", LUpperArm, new Vector3(0f, -UpperArm, 0f));
            RLowerArm = Bone("RightLowerArm", RUpperArm, new Vector3(0f, -UpperArm, 0f));
            LHand = Bone("LeftHand", LLowerArm, new Vector3(0f, -LowerArm, 0f));
            RHand = Bone("RightHand", RLowerArm, new Vector3(0f, -LowerArm, 0f));
            LUpperLeg = Bone("LeftUpperLeg", Hips, new Vector3(-0.095f * w, -0.04f, 0f));
            RUpperLeg = Bone("RightUpperLeg", Hips, new Vector3(0.095f * w, -0.04f, 0f));
            LLowerLeg = Bone("LeftLowerLeg", LUpperLeg, new Vector3(0f, -UpperLeg, 0f));
            RLowerLeg = Bone("RightLowerLeg", RUpperLeg, new Vector3(0f, -UpperLeg, 0f));
            LFoot = Bone("LeftFoot", LLowerLeg, new Vector3(0f, -LowerLeg, 0f));
            RFoot = Bone("RightFoot", RLowerLeg, new Vector3(0f, -LowerLeg, 0f));

            // ---------------- body (skin; clothes go over the top)
            Part(Hips, PrimitiveType.Sphere, new Vector3(0f, 0.02f, 0f), new Vector3(0.33f * w, 0.2f, 0.21f), skin);
            Part(spine, PrimitiveType.Capsule, new Vector3(0f, 0.06f, 0f), new Vector3(0.29f * w, 0.14f, 0.19f), skin);
            Part(Chest, PrimitiveType.Capsule, new Vector3(0f, 0.08f, 0f), new Vector3(0.34f * w, 0.15f, 0.21f * (d.Build == 2 ? 1.08f : 1f)), skin);
            Part(Chest, PrimitiveType.Sphere, new Vector3(0f, 0.15f, 0f), new Vector3(0.4f * w, 0.1f, 0.18f), skin);        // shoulders
            Part(Neck, PrimitiveType.Capsule, new Vector3(0f, 0.03f, 0f), new Vector3(0.1f, 0.07f, 0.1f), skin, null, _headParts);
            for (int s = 0; s < 2; s++)
            {
                var ua = s == 0 ? LUpperArm : RUpperArm; var la = s == 0 ? LLowerArm : RLowerArm; var hd = s == 0 ? LHand : RHand;
                Limb(ua, UpperArm, 0.052f * w, 0.042f * w, skin);
                Limb(la, LowerArm, 0.04f * w, 0.031f, skin);
                // hand: palm + thumb + finger block
                Part(hd, PrimitiveType.Capsule, new Vector3(0f, -0.06f, 0f), new Vector3(0.075f, 0.05f, 0.035f), skin, null, _handParts);
                Part(hd, PrimitiveType.Capsule, new Vector3(0f, -0.125f, 0f), new Vector3(0.07f, 0.04f, 0.028f), skin, null, _handParts);
                Part(hd, PrimitiveType.Capsule, new Vector3((s == 0 ? 1f : -1f) * 0.035f, -0.05f, 0.015f), new Vector3(0.022f, 0.035f, 0.022f), skin, new Vector3(0f, 0f, (s == 0 ? 1f : -1f) * 25f), _handParts);
                var ul = s == 0 ? LUpperLeg : RUpperLeg; var ll = s == 0 ? LLowerLeg : RLowerLeg; var ft = s == 0 ? LFoot : RFoot;
                Limb(ul, UpperLeg, 0.078f * w, 0.058f * w, skin);
                Limb(ll, LowerLeg, 0.055f * w, 0.04f, skin);
                Part(ft, PrimitiveType.Capsule, new Vector3(0f, -0.03f, 0.06f), new Vector3(0.085f, 0.11f, 0.06f), skin, new Vector3(90f, 0f, 0f));
            }

            BuildHead(d, skin);
            Clothes.Dress(this, d);
            CurrentCat = Cat.Skin;
            _visProbe = _parts.Count > 2 ? _parts[2].R : null;
            _topNow = d.ClothColor(Slot.Top);
            if (_capsule != null) { _capColor = new Color(-1f, 0f, 0f); FollowCapsuleColour(); }
            ApplyVrVisibility(true);
        }

        private void BuildHead(AvatarData d, Color skin)
        {
            var hp = _headParts;
            Color dark = new Color(0.08f, 0.06f, 0.05f), white = new Color(0.95f, 0.95f, 0.93f);
            Color lips = Color.Lerp(skin, new Color(0.7f, 0.3f, 0.3f), 0.45f);
            Color brow = Color.Lerp(d.HairTint, dark, 0.3f);
            Part(Head, PrimitiveType.Sphere, new Vector3(0f, 0.1f, 0f), new Vector3(0.19f, 0.235f, 0.215f), skin, null, hp);       // skull
            Part(Head, PrimitiveType.Sphere, new Vector3(0f, 0.03f, 0.025f), new Vector3(0.15f, 0.13f, 0.16f), skin, null, hp);    // jaw
            Part(Head, PrimitiveType.Capsule, new Vector3(0f, 0.09f, 0.105f), new Vector3(0.03f, 0.025f, 0.035f), skin, new Vector3(-15f, 0f, 0f), hp); // nose
            for (int s = -1; s <= 1; s += 2)
            {
                CurrentCat = Cat.Eyes;
                Part(Head, PrimitiveType.Sphere, new Vector3(0.042f * s, 0.12f, 0.088f), new Vector3(0.036f, 0.022f, 0.02f), white, null, hp);
                CurrentCat = Cat.Hair;
                Part(Head, PrimitiveType.Sphere, new Vector3(0.042f * s, 0.12f, 0.097f), new Vector3(0.016f, 0.016f, 0.008f), new Color(0.25f, 0.17f, 0.1f), null, hp);
                Part(Head, PrimitiveType.Cube, new Vector3(0.045f * s, 0.148f, 0.096f), new Vector3(0.042f, 0.008f, 0.012f), brow, new Vector3(0f, 0f, -6f * s), hp);
                CurrentCat = Cat.Skin;
                Part(Head, PrimitiveType.Sphere, new Vector3(0.095f * s, 0.105f, 0f), new Vector3(0.025f, 0.055f, 0.035f), skin, null, hp); // ears
            }
            Part(Head, PrimitiveType.Capsule, new Vector3(0f, 0.04f, 0.093f), new Vector3(0.018f, 0.026f, 0.012f), lips, new Vector3(0f, 0f, 90f), hp);
            CurrentCat = Cat.Hair;
            Hair(d);
            CurrentCat = Cat.Skin;
        }

        private void Hair(AvatarData d)
        {
            Color c = d.HairTint;
            var hp = _headParts;
            switch (d.Hair)
            {
                case 1: // short
                    Part(Head, PrimitiveType.Sphere, new Vector3(0f, 0.145f, -0.01f), new Vector3(0.2f, 0.18f, 0.215f), c, null, hp);
                    Part(Head, PrimitiveType.Sphere, new Vector3(0f, 0.175f, 0.055f), new Vector3(0.17f, 0.07f, 0.12f), c, new Vector3(-15f, 0f, 0f), hp);
                    break;
                case 2: // long
                    Part(Head, PrimitiveType.Sphere, new Vector3(0f, 0.14f, -0.012f), new Vector3(0.205f, 0.2f, 0.22f), c, null, hp);
                    Part(Head, PrimitiveType.Cube, new Vector3(0f, 0.0f, -0.07f), new Vector3(0.19f, 0.26f, 0.08f), c, null, hp);
                    for (int s = -1; s <= 1; s += 2) Part(Head, PrimitiveType.Cube, new Vector3(0.09f * s, 0.02f, -0.02f), new Vector3(0.035f, 0.22f, 0.1f), c, null, hp);
                    break;
                case 3: // ponytail
                    Part(Head, PrimitiveType.Sphere, new Vector3(0f, 0.145f, -0.012f), new Vector3(0.2f, 0.19f, 0.218f), c, null, hp);
                    Part(Head, PrimitiveType.Capsule, new Vector3(0f, 0.08f, -0.14f), new Vector3(0.06f, 0.1f, 0.06f), c, new Vector3(-25f, 0f, 0f), hp);
                    break;
                case 4: // curly
                    for (int i = 0; i < 14; i++)
                    {
                        float a = i / 14f * Mathf.PI * 2f;
                        Part(Head, PrimitiveType.Sphere, new Vector3(Mathf.Cos(a) * 0.08f, 0.17f + Mathf.Sin(i * 1.7f) * 0.02f, Mathf.Sin(a) * 0.085f - 0.01f), Vector3.one * 0.09f, c, null, hp);
                    }
                    Part(Head, PrimitiveType.Sphere, new Vector3(0f, 0.2f, -0.01f), new Vector3(0.18f, 0.12f, 0.19f), c, null, hp);
                    break;
                case 5: // buzz cut
                    Part(Head, PrimitiveType.Sphere, new Vector3(0f, 0.125f, -0.005f), new Vector3(0.196f, 0.2f, 0.218f), Color.Lerp(c, d.SkinColor, 0.35f), null, hp);
                    break;
                case 6: // spiky
                    Part(Head, PrimitiveType.Sphere, new Vector3(0f, 0.15f, -0.01f), new Vector3(0.2f, 0.17f, 0.215f), c, null, hp);
                    for (int i = 0; i < 9; i++)
                        Part(Head, PrimitiveType.Capsule, new Vector3((i % 3 - 1) * 0.05f, 0.22f, (i / 3 - 1) * 0.05f), new Vector3(0.035f, 0.05f, 0.035f), c, new Vector3((i / 3 - 1) * -25f, 0f, (i % 3 - 1) * 25f), hp);
                    break;
            }
        }

        /// <summary>A slot's attachment point (where you drop an item in VR to put it on).</summary>
        public Vector3 SlotPoint(Slot s)
        {
            switch (s)
            {
                case Slot.Hat: return Head.TransformPoint(new Vector3(0f, 0.22f, 0f));
                case Slot.Glasses: return Head.TransformPoint(new Vector3(0f, 0.12f, 0.12f));
                case Slot.Top: return Chest.position;
                case Slot.Bottoms: return Hips.position - Vector3.up * 0.15f;
                case Slot.Shoes: return (LFoot.position + RFoot.position) * 0.5f;
                default: return Chest.position;
            }
        }

        // ================================================================== animation

        private void LateUpdate()
        {
            if (_model == null) return;
            if (_capsule != null && Time.time >= _colorCheckAt) { _colorCheckAt = Time.time + 0.2f; FollowCapsuleColour(); }
            // other people off screen: don't bother moving their arms and legs
            if (!_isLocal && _visProbe != null && !_visProbe.isVisible) { _lastPos = transform.position; return; }
            bool vr = _isLocal && VrRig.Active;
            ApplyVrVisibility(!vr);
            if (vr) PoseVR(); else PoseWalk();
        }

        /// <summary>Your own head is invisible to you in VR (only its shadow is left) and the VR finger-hands replace these hands.</summary>
        private void ApplyVrVisibility(bool show)
        {
            float key = show ? 1f : 0f;
            if (_vrMode == key) return;
            _vrMode = key;
            foreach (var r in _headParts) if (r != null) r.shadowCastingMode = show ? ShadowCastingMode.On : ShadowCastingMode.ShadowsOnly;
            foreach (var r in _handParts) if (r != null) r.forceRenderingOff = !show;
        }

        /// <summary>Others' tops take their capsule's colour: always for bots, and for players only when they're IT (red).</summary>
        private void FollowCapsuleColour()
        {
            if (_capsule == null) return;
            var m = _capsule.sharedMaterial;
            if (m == null) return;
            Color c = m.color;
            if (c == _capColor) return;
            _capColor = c;
            bool itRed = c.r > 0.85f && c.g < 0.3f && c.b < 0.3f;
            Color want = (_followAlways || itRed) ? new Color(c.r, c.g, c.b, 1f) : Data.ClothColor(Slot.Top);
            if (want == _topNow) return;
            Color was = _topNow; _topNow = want;
            var mat = Mat(want);
            foreach (var p in _parts)
                if (p.C == Cat.Top && p.R != null && (p.Col == Data.ClothColor(Slot.Top) || p.R.sharedMaterial.color == was)) p.R.sharedMaterial = mat;
        }

        private void PoseWalk()
        {
            Vector3 p = transform.position;
            Vector3 v = (p - _lastPos) / Mathf.Max(0.0001f, Time.deltaTime);
            _lastPos = p;
            v.y = 0f;
            float sp = v.magnitude;
            if (sp > 30f) sp = 0f;   // teleports
            _speed = Mathf.Lerp(_speed, sp, 1f - Mathf.Exp(-10f * Time.deltaTime));
            _phase += Time.deltaTime * (_speed > 0.3f ? Mathf.Lerp(5.5f, 11f, Mathf.Clamp01(_speed / 7f)) : 0f);
            WalkPose(_phase, _speed, Mathf.Sin(Time.time * 1.6f) * 1.2f);
            ReachPose();
        }

        /// <summary>The running/standing pose at a point in the stride (also used to bake the crowd's walk frames).</summary>
        public void WalkPose(float phase, float speed, float breathe)
        {
            if (_model == null) return;
            float run = Mathf.Clamp01(speed / 7f);
            float swing = Mathf.Clamp01(speed / 2f) * Mathf.Lerp(28f, 50f, run);
            float s = Mathf.Sin(phase);
            float cosP = Mathf.Cos(phase);

            // the avatar faces the way the player is facing (dances and the like turn the whole player)
            _model.localRotation = Quaternion.identity;
            Hips.localPosition = new Vector3(0f, HipHeight, 0f);
            _model.localPosition = new Vector3(0f, Mathf.Abs(cosP) * 0.05f * run, 0f);
            Hips.localRotation = Quaternion.Euler(0f, s * 6f * run, 0f);
            Chest.parent.localRotation = Quaternion.Euler(run * 10f, -s * 9f * run, 0f);
            Neck.localRotation = Quaternion.Euler(-run * 8f + breathe * 0.3f, 0f, 0f);
            Head.localRotation = Quaternion.identity;

            LUpperLeg.localRotation = Quaternion.Euler(-s * swing, 0f, 0f);
            RUpperLeg.localRotation = Quaternion.Euler(s * swing, 0f, 0f);
            LLowerLeg.localRotation = Quaternion.Euler(Mathf.Max(0f, cosP) * swing * 1.4f, 0f, 0f);
            RLowerLeg.localRotation = Quaternion.Euler(Mathf.Max(0f, -cosP) * swing * 1.4f, 0f, 0f);
            LFoot.localRotation = Quaternion.Euler(-s * swing * 0.3f, 0f, 0f);
            RFoot.localRotation = Quaternion.Euler(s * swing * 0.3f, 0f, 0f);

            float armOut = 6f + breathe;
            LUpperArm.localRotation = Quaternion.Euler(s * swing * 0.9f, 0f, -armOut);
            RUpperArm.localRotation = Quaternion.Euler(-s * swing * 0.9f, 0f, armOut);
            float elbow = 12f + run * 70f;
            LLowerArm.localRotation = Quaternion.Euler(-elbow - Mathf.Max(0f, s) * 20f * run, 0f, 0f);
            RLowerArm.localRotation = Quaternion.Euler(-elbow - Mathf.Max(0f, -s) * 20f * run, 0f, 0f);
            LHand.localRotation = RHand.localRotation = Quaternion.identity;
        }

        private void ReachPose()
        {
            // tag reach: the right arm shoots out towards whoever you tagged
            float rt = (Time.time - _reachT) / 0.45f;
            if (rt >= 0f && rt < 1f)
            {
                float k = Mathf.Sin(rt * Mathf.PI);
                Vector3 target = Vector3.Lerp(RUpperArm.position + transform.forward * 0.2f - Vector3.up * 0.5f,
                                              _reachAt + Vector3.up * 0.2f, k);
                float reach = (UpperArm + LowerArm) * transform.lossyScale.y * 0.98f;
                Vector3 dir = target - RUpperArm.position;
                if (dir.magnitude > reach) target = RUpperArm.position + dir.normalized * reach;
                TwoBone(RUpperArm, RLowerArm, RHand, target, transform.right - transform.up * 0.5f, UpperArm, LowerArm);
            }
        }

        private void PoseVR()
        {
            // body turns to face where you look (lazily, like a real neck), feet stay under you
            float headYaw = VrRig.HeadRot.eulerAngles.y;
            if (Mathf.Abs(Mathf.DeltaAngle(_bodyYaw, headYaw)) > 40f || _speed > 0.5f) _bodyYaw = Mathf.MoveTowardsAngle(_bodyYaw, headYaw, 240f * Time.deltaTime);
            else _bodyYaw = Mathf.LerpAngle(_bodyYaw, headYaw, 1f - Mathf.Exp(-1.5f * Time.deltaTime));
            _model.rotation = Quaternion.Euler(0f, _bodyYaw, 0f);

            // crouching: the hips drop by however much lower your head is than standing height, knees bend
            float scale = transform.lossyScale.y;
            float standEye = 1.62f * scale;
            float eye = VrRig.HeadPos.y - transform.position.y;
            float drop = Mathf.Clamp(standEye - eye, 0f, 0.6f * scale) / scale;
            _model.localPosition = Vector3.zero;
            Hips.localPosition = new Vector3(0f, HipHeight - drop, -drop * 0.25f);
            Hips.localRotation = Quaternion.identity;
            Chest.parent.localRotation = Quaternion.Euler(drop * 40f, 0f, 0f);

            // head follows the headset (neck takes the pitch, the head takes the rest)
            Quaternion rel = Quaternion.Inverse(_model.rotation) * VrRig.HeadRot;
            Neck.localRotation = Quaternion.Slerp(Quaternion.identity, rel, 0.3f);
            Head.rotation = VrRig.HeadRot;

            // legs: feet planted under the hips, knees bend forward when you crouch
            for (int s = 0; s < 2; s++)
            {
                var ul = s == 0 ? LUpperLeg : RUpperLeg; var ll = s == 0 ? LLowerLeg : RLowerLeg; var ft = s == 0 ? LFoot : RFoot;
                Vector3 foot = new Vector3(ul.position.x, transform.position.y + 0.07f * scale, ul.position.z);
                TwoBone(ul, ll, ft, foot, _model.forward, UpperLeg, LowerLeg);
                ft.rotation = _model.rotation;
            }

            // arms reach for your real hands
            for (int s = 0; s < 2; s++)
            {
                var ua = s == 0 ? LUpperArm : RUpperArm; var la = s == 0 ? LLowerArm : RLowerArm; var hd = s == 0 ? LHand : RHand;
                Vector3 wrist = VrRig.Hands[s] + VrRig.HandRots[s] * new Vector3(0f, -0.01f, -0.09f);
                Vector3 hint = (s == 0 ? -_model.right : _model.right) * 0.8f - _model.up * 0.6f - _model.forward * 0.3f;
                TwoBone(ua, la, hd, wrist, hint, UpperArm, LowerArm);
                hd.rotation = VrRig.HandRots[s] * Quaternion.Euler(-90f, 0f, 0f);
            }
            _speed = 0f;
        }

        /// <summary>Two-bone IK: bends a limb (upper → lower → end, each pointing down its own -Y) so 'end' lands on target.</summary>
        private void TwoBone(Transform upper, Transform lower, Transform end, Vector3 target, Vector3 hint, float l1Local, float l2Local)
        {
            float sc = transform.lossyScale.y;
            float l1 = l1Local * sc, l2 = l2Local * sc;
            Vector3 a = upper.position;
            Vector3 toT = target - a;
            float d = Mathf.Clamp(toT.magnitude, Mathf.Abs(l1 - l2) + 0.01f, l1 + l2 - 0.001f);
            Vector3 dir = toT.sqrMagnitude > 1e-6f ? toT.normalized : -transform.up;
            float along = (l1 * l1 - l2 * l2 + d * d) / (2f * d);
            float h = Mathf.Sqrt(Mathf.Max(0f, l1 * l1 - along * along));
            Vector3 bend = Vector3.ProjectOnPlane(hint, dir);
            if (bend.sqrMagnitude < 1e-6f) bend = Vector3.ProjectOnPlane(transform.forward, dir);
            bend.Normalize();
            Vector3 elbow = a + dir * along + bend * h;
            Vector3 endPos = a + dir * d;
            upper.rotation = Quaternion.LookRotation(Perp(a - elbow, bend), (a - elbow).normalized);
            lower.rotation = Quaternion.LookRotation(Perp(elbow - endPos, bend), (elbow - endPos).normalized);
        }

        private static Vector3 Perp(Vector3 up, Vector3 bend)
        {
            Vector3 f = Vector3.ProjectOnPlane(bend, up.normalized);
            return f.sqrMagnitude > 1e-6f ? f.normalized : Vector3.Cross(up.normalized, Vector3.right).normalized;
        }
    }
}
