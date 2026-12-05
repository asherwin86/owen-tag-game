using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using TagGame.Avatars;
using TagGame.Gameplay;

namespace TagGame.UI
{
    /// <summary>
    /// The title screen's "live" window: a little stage far away from the game world where people play tag, a crowd
    /// wanders a plaza, a car drives round the block and people dance, with a camera that cuts between shots and a caption
    /// for each thing you can do in the game. Only runs while the title screen is showing.
    /// </summary>
    public class LiveFeed : MonoBehaviour
    {
        private static readonly Vector3 Stage = new Vector3(0f, -900f, 0f);
        private const float Half = 22f;

        private RectTransform _panel, _frame;
        private RawImage _view;
        private TMP_Text _caption, _sub;
        private Image _fade, _liveDot;
        private Material _red; private Material[] _shirts;
        private readonly List<Image> _dots = new List<Image>();
        private Camera _cam;
        private RenderTexture _rt;
        private GameObject _root;
        private Material _base;

        private class Actor { public Transform T; public Renderer Body; public Vector3 Goal; public float Speed; public bool It; public float SafeUntil; public bool Dancer; public float Spin; public float Phase = Random.Range(0f, 10f); }
        private readonly List<Actor> _actors = new List<Actor>();
        private Transform _car; private float _carT;
        private readonly List<Material> _mats = new List<Material>();

        // crowd (the baked human, GPU-instanced)
        private Vector3[] _crowdPos, _crowdGoal; private float[] _crowdYaw; private int _crowdN = 260;
        private Material _crowdSkin, _crowdLegs, _crowdHair; private Material[] _crowdTops;
        private readonly Matrix4x4[] _mBuf = new Matrix4x4[1023];

        private struct Shot { public string Title, Sub; public System.Func<float, (Vector3 pos, Vector3 look)> Cam; }
        private readonly List<Shot> _shots = new List<Shot>();
        private int _shot; private float _shotT;
        private const float ShotLen = 5.5f;

        public void Init(RectTransform startPanel)
        {
            _panel = startPanel;
            var pr = FindFirstObjectByType<PlayerController>()?.GetComponent<Renderer>();
            _base = pr != null ? pr.sharedMaterial : null;
            BuildUi();
            BuildStage();
            BuildShots();
        }

        // ================================================================== the window

        private void BuildUi()
        {
            _frame = New("LiveFeed", _panel);
            _frame.anchorMin = new Vector2(1f, 0.5f); _frame.anchorMax = new Vector2(1f, 0.5f); _frame.pivot = new Vector2(1f, 0.5f);
            _frame.anchoredPosition = new Vector2(-60f, 20f);
            _frame.sizeDelta = new Vector2(1120f, 660f);
            // glowing border (lip underneath + rounded frame)
            var lip = New("Lip", _frame); Stretch(lip, 0f); lip.anchoredPosition = new Vector2(0f, -12f);
            var li = lip.gameObject.AddComponent<Image>(); li.sprite = TitleScreen.Round; li.type = Image.Type.Sliced; li.color = new Color(0.25f, 0.08f, 0.4f); li.raycastTarget = false;
            var border = New("Border", _frame); Stretch(border, 0f);
            var bi = border.gameObject.AddComponent<Image>(); bi.sprite = TitleScreen.Round; bi.type = Image.Type.Sliced; bi.raycastTarget = false;
            bi.color = TitleScreen.Magenta;
            var inner = New("View", _frame); Stretch(inner, 10f);
            _view = inner.gameObject.AddComponent<RawImage>(); _view.raycastTarget = false;
            _rt = new RenderTexture(1280, 740, 24) { name = "LiveFeedRT", antiAliasing = 2 };
            _view.texture = _rt;
            var fade = New("Fade", inner); Stretch(fade, 0f);
            _fade = fade.gameObject.AddComponent<Image>(); _fade.color = new Color(0f, 0f, 0f, 0f); _fade.raycastTarget = false;

            // LIVE badge
            var badge = New("Live", _frame);
            badge.anchorMin = badge.anchorMax = badge.pivot = new Vector2(0f, 1f);
            badge.anchoredPosition = new Vector2(30f, -28f); badge.sizeDelta = new Vector2(118f, 40f);
            var bim = badge.gameObject.AddComponent<Image>(); bim.sprite = TitleScreen.Round; bim.type = Image.Type.Sliced; bim.color = new Color(0.9f, 0.1f, 0.2f); bim.raycastTarget = false;
            var dot = New("Dot", badge);
            dot.anchorMin = dot.anchorMax = dot.pivot = new Vector2(0f, 0.5f);
            dot.anchoredPosition = new Vector2(16f, 0f); dot.sizeDelta = new Vector2(14f, 14f);
            var ddi = dot.gameObject.AddComponent<Image>(); ddi.sprite = TitleScreen.Round; ddi.type = Image.Type.Sliced; ddi.color = Color.white; ddi.raycastTarget = false;
            _liveDot = ddi;
            Label(badge, "LIVE", 22, TextAlignmentOptions.Center, Color.white, new Vector2(22f, 0f)).fontStyle = FontStyles.Bold;

            // caption bar
            var bar = New("Caption", _frame);
            bar.anchorMin = new Vector2(0f, 0f); bar.anchorMax = new Vector2(1f, 0f); bar.pivot = new Vector2(0.5f, 0f);
            bar.anchoredPosition = new Vector2(0f, 10f); bar.sizeDelta = new Vector2(-20f, 120f);
            var cbg = bar.gameObject.AddComponent<Image>(); cbg.color = new Color(0.03f, 0.02f, 0.08f, 0.72f); cbg.raycastTarget = false;
            _caption = Label(bar, "", 42, TextAlignmentOptions.Left, TitleScreen.Yellow, new Vector2(36f, 18f));
            _caption.fontStyle = FontStyles.Bold;
            _sub = Label(bar, "", 24, TextAlignmentOptions.Left, new Color(1f, 1f, 1f, 0.85f), new Vector2(36f, -26f));
            for (int i = 0; i < 6; i++)
            {
                var d = New("Dot", bar);
                d.anchorMin = d.anchorMax = d.pivot = new Vector2(1f, 0.5f);
                d.anchoredPosition = new Vector2(-30f - (5 - i) * 26f, 0f); d.sizeDelta = new Vector2(14f, 14f);
                var di = d.gameObject.AddComponent<Image>(); di.sprite = TitleScreen.Round; di.type = Image.Type.Sliced; di.raycastTarget = false;
                _dots.Add(di);
            }
        }

        // ================================================================== the stage

        private Material Mat(Color c)
        {
            var m = _base != null ? new Material(_base) : new Material(Shader.Find("Universal Render Pipeline/Lit"));
            m.mainTexture = null; m.color = c; m.enableInstancing = true;
            _mats.Add(m);
            return m;
        }

        private GameObject Block(PrimitiveType t, Vector3 p, Vector3 s, Color c, Vector3? e = null, Transform parent = null)
        {
            var g = GameObject.CreatePrimitive(t);
            var col = g.GetComponent<Collider>(); if (col != null) Destroy(col);
            g.transform.SetParent(parent != null ? parent : _root.transform, false);
            g.transform.localPosition = p; g.transform.localScale = s;
            if (e.HasValue) g.transform.localEulerAngles = e.Value;
            g.GetComponent<Renderer>().sharedMaterial = Mat(c);
            return g;
        }

        private void BuildStage()
        {
            _root = new GameObject("LiveFeedStage");
            _root.transform.position = Stage;
            Color grass = new Color(0.33f, 0.62f, 0.3f), road = new Color(0.22f, 0.22f, 0.24f), paving = new Color(0.72f, 0.68f, 0.62f);
            Block(PrimitiveType.Cube, new Vector3(0f, -0.5f, 0f), new Vector3(120f, 1f, 120f), grass);
            // a road loop round the block
            float R = 30f;
            Block(PrimitiveType.Cube, new Vector3(0f, 0.01f, R), new Vector3(2f * R + 8f, 0.02f, 8f), road);
            Block(PrimitiveType.Cube, new Vector3(0f, 0.01f, -R), new Vector3(2f * R + 8f, 0.02f, 8f), road);
            Block(PrimitiveType.Cube, new Vector3(R, 0.01f, 0f), new Vector3(8f, 0.02f, 2f * R + 8f), road);
            Block(PrimitiveType.Cube, new Vector3(-R, 0.01f, 0f), new Vector3(8f, 0.02f, 2f * R + 8f), road);
            // a plaza in the middle where the tag game happens
            Block(PrimitiveType.Cylinder, new Vector3(0f, 0.005f, 0f), new Vector3(2f * Half + 4f, 0.01f, 2f * Half + 4f), paving);
            Block(PrimitiveType.Cylinder, new Vector3(0f, 0.4f, 0f), new Vector3(3f, 0.4f, 3f), new Color(0.6f, 0.6f, 0.65f));
            Block(PrimitiveType.Cylinder, new Vector3(0f, 0.75f, 0f), new Vector3(2.4f, 0.05f, 2.4f), new Color(0.3f, 0.6f, 0.95f));
            // houses and trees outside the road
            var rnd = new System.Random(7);
            Color[] walls = { new Color(0.95f, 0.85f, 0.7f), new Color(0.8f, 0.9f, 0.95f), new Color(0.95f, 0.75f, 0.75f), new Color(0.85f, 0.95f, 0.8f) };
            for (int i = 0; i < 16; i++)
            {
                float a = i / 16f * Mathf.PI * 2f;
                Vector3 p = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 44f;
                float h = 4f + (float)rnd.NextDouble() * 5f;
                var house = Block(PrimitiveType.Cube, p + Vector3.up * h * 0.5f, new Vector3(7f, h, 7f), walls[i % 4], new Vector3(0f, -a * Mathf.Rad2Deg, 0f));
                Block(PrimitiveType.Cube, p + Vector3.up * (h + 0.9f), new Vector3(5f, 5f, 7.4f), new Color(0.7f, 0.25f, 0.2f), new Vector3(45f, -a * Mathf.Rad2Deg + 90f, 90f));
            }
            for (int i = 0; i < 26; i++)
            {
                float a = (i + 0.5f) / 26f * Mathf.PI * 2f;
                Vector3 p = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * (36f + (i % 3));
                Block(PrimitiveType.Cylinder, p + Vector3.up * 1.2f, new Vector3(0.4f, 1.2f, 0.4f), new Color(0.4f, 0.27f, 0.15f));
                Block(PrimitiveType.Sphere, p + Vector3.up * 3.2f, Vector3.one * 2.8f, new Color(0.2f, 0.5f + (i % 3) * 0.06f, 0.22f));
            }
            // light for the stage (the sun may not shine this far down if it's a spot or the scene changes it)
            var lg = new GameObject("FeedLight"); lg.transform.SetParent(_root.transform, false);
            lg.transform.localPosition = new Vector3(0f, 30f, 0f);
            var l = lg.AddComponent<Light>(); l.type = LightType.Point; l.range = 90f; l.intensity = 1.2f; l.color = new Color(1f, 0.96f, 0.88f);

            // the car
            _car = new GameObject("Car").transform; _car.SetParent(_root.transform, false);
            Block(PrimitiveType.Cube, new Vector3(0f, 0.6f, 0f), new Vector3(1.9f, 0.7f, 4.4f), new Color(0.9f, 0.1f, 0.15f), null, _car);
            Block(PrimitiveType.Cube, new Vector3(0f, 1.2f, -0.3f), new Vector3(1.7f, 0.6f, 2.2f), new Color(0.15f, 0.2f, 0.3f), null, _car);
            for (int w = 0; w < 4; w++)
                Block(PrimitiveType.Cylinder, new Vector3(w % 2 == 0 ? -0.95f : 0.95f, 0.35f, w < 2 ? 1.4f : -1.4f), new Vector3(0.7f, 0.12f, 0.7f), new Color(0.08f, 0.08f, 0.08f), new Vector3(0f, 0f, 90f), _car);

            _red = Mat(new Color(1f, 0.15f, 0.15f));
            _shirts = new Material[6];
            for (int i = 0; i < _shirts.Length; i++) _shirts[i] = Mat(Palette.Clothes[(i * 2 + 1) % Palette.Clothes.Length]);
            // tag players (the real human body) and dancers
            string[] names = { "Owen", "Mia", "Leo", "Ava", "Kai", "Zoe", "Max" };
            for (int i = 0; i < names.Length; i++) AddActor(names[i], i == 0, new Vector3(Random.Range(-Half, Half) * 0.6f, 0f, Random.Range(-Half, Half) * 0.6f), false);
            AddActor("Dancer A", false, new Vector3(-26f, 0f, -38f), true);
            AddActor("Dancer B", false, new Vector3(-23f, 0f, -38f), true);
            AddActor("Model", false, new Vector3(26f, 0f, -38f), true).Spin = 1f;

            // the crowd: hundreds of baked humans
            if (_base != null) HumanBake.Make(_base);
            _crowdSkin = Mat(Palette.Skin[2]); _crowdLegs = Mat(Palette.Clothes[0]); _crowdHair = Mat(Palette.Hair[1]);
            _crowdTops = new[] { Mat(TitleScreen.Cyan), Mat(TitleScreen.Magenta), Mat(TitleScreen.Yellow), Mat(TitleScreen.Orange), Mat(Palette.Clothes[1]) };
            _crowdPos = new Vector3[_crowdN]; _crowdGoal = new Vector3[_crowdN]; _crowdYaw = new float[_crowdN];
            for (int i = 0; i < _crowdN; i++) { _crowdPos[i] = CrowdSpot(); _crowdGoal[i] = CrowdSpot(); }
        }

        private static Vector3 CrowdSpot() => new Vector3(Random.Range(10f, 60f), 0f, Random.Range(36f, 60f));

        private Actor AddActor(string name, bool it, Vector3 p, bool dancer)
        {
            var body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            var col = body.GetComponent<Collider>(); if (col != null) Destroy(col);
            body.name = name;
            body.transform.SetParent(_root.transform, false);
            body.transform.localPosition = p + Vector3.up;
            var r = body.GetComponent<Renderer>();
            r.sharedMaterial = it ? _red : _shirts[_actors.Count % _shirts.Length];
            HumanAvatar.AttachToOther(body, name);
            var a = new Actor { T = body.transform, Body = r, It = it, Speed = Random.Range(4.2f, 5.2f), Dancer = dancer, Goal = p };
            _actors.Add(a);
            return a;
        }

        private void BuildShots()
        {
            Actor It() { foreach (var a in _actors) if (a.It) return a; return _actors[0]; }
            Vector3 S(Vector3 local) => Stage + local;
            _shots.Add(new Shot { Title = "TAG YOUR FRIENDS", Sub = "Whoever is IT chases everyone else. Touch someone to pass it on!",
                Cam = t => { var it = It(); Vector3 f = it.T.forward; return (it.T.position - f * 7f + Vector3.up * 3.5f, it.T.position + f * 3f); } });
            _shots.Add(new Shot { Title = "MEGA MODE", Sub = "Giant cities and countries with up to a trillion bots",
                Cam = t => (S(new Vector3(-10f + t * 3f, 26f, 10f)), S(new Vector3(35f, 0f, 48f))) });
            _shots.Add(new Shot { Title = "DRIVE CARS", Sub = "Self-driving, traffic lights, indicators and auto park",
                Cam = t => (_car.position - _car.forward * 9f + Vector3.up * 3.5f + _car.right * 2f, _car.position + _car.forward * 4f) });
            _shots.Add(new Shot { Title = "DANCE", Sub = "Open the dance wheel and show off your moves",
                Cam = t => (S(new Vector3(-24.5f + Mathf.Sin(t * 0.5f) * 4f, 2.2f, -31f)), S(new Vector3(-24.5f, 1.1f, -38f))) });
            _shots.Add(new Shot { Title = "MAKE YOUR CHARACTER", Sub = "Pick your look and clothes in the Wardrobe",
                Cam = t => (S(new Vector3(26f, 1.5f, -34.5f)), S(new Vector3(26f, 1.15f, -38f))) });
            _shots.Add(new Shot { Title = "PLAY ANYWHERE", Sub = "PC, web, phone, Android TV and Meta Quest VR",
                Cam = t => { float a = t * 0.15f + 1f; return (S(new Vector3(Mathf.Cos(a) * 30f, 16f, Mathf.Sin(a) * 30f)), S(Vector3.zero)); } });

            var camGo = new GameObject("LiveFeedCamera");
            camGo.transform.SetParent(_root.transform, false);
            _cam = camGo.AddComponent<Camera>();
            _cam.targetTexture = _rt;
            _cam.fieldOfView = 55f; _cam.nearClipPlane = 0.2f; _cam.farClipPlane = 300f;
            _cam.stereoTargetEye = StereoTargetEyeMask.None;
            _cam.depth = -20f;
            _cam.clearFlags = CameraClearFlags.Skybox;
            if (RenderSettings.skybox == null) { _cam.clearFlags = CameraClearFlags.SolidColor; _cam.backgroundColor = new Color(0.55f, 0.75f, 0.95f); }
            SetCaption();
        }

        // ================================================================== running

        private void Update()
        {
            bool on = _panel != null && _panel.gameObject.activeInHierarchy && _frame != null && _frame.gameObject.activeInHierarchy;
            if (_root != null && _root.activeSelf != on) _root.SetActive(on);
            if (!on) return;
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            Simulate(dt);

            _shotT += dt;
            if (_shotT > ShotLen) { _shotT = 0f; _shot = (_shot + 1) % _shots.Count; SetCaption(); }
            var (pos, look) = _shots[_shot].Cam(_shotT);
            _cam.transform.position = pos;
            _cam.transform.rotation = Quaternion.LookRotation((look - pos).normalized, Vector3.up);
            // quick dip to black between shots
            float edge = Mathf.Min(_shotT, ShotLen - _shotT);
            _fade.color = new Color(0f, 0f, 0f, Mathf.Clamp01(1f - edge / 0.25f));
            DrawCrowd();
            if (_liveDot != null) _liveDot.color = new Color(1f, 1f, 1f, 0.4f + 0.6f * Mathf.Abs(Mathf.Sin(Time.unscaledTime * 3f)));
        }

        private void SetCaption()
        {
            _caption.text = _shots[_shot].Title;
            _sub.text = _shots[_shot].Sub;
            for (int i = 0; i < _dots.Count; i++) _dots[i].color = i == _shot ? TitleScreen.Yellow : new Color(1f, 1f, 1f, 0.3f);
        }

        private void Simulate(float dt)
        {
            Actor it = null;
            foreach (var a in _actors) if (a.It && !a.Dancer) it = a;
            foreach (var a in _actors)
            {
                Vector3 p = a.T.localPosition; p.y = 1f;
                if (a.Dancer)
                {
                    // dancers spin and bounce (the model on the wardrobe spot just turns slowly)
                    float t = Time.unscaledTime + a.Phase;
                    if (a.Spin > 0f) a.T.localRotation = Quaternion.Euler(0f, t * 25f, 0f);
                    else { a.T.localRotation = Quaternion.Euler(0f, 180f + Mathf.Sin(t * 3f) * 50f, Mathf.Sin(t * 6f) * 8f); p.y = 1f + Mathf.Abs(Mathf.Sin(t * 6f)) * 0.25f; }
                    a.T.localPosition = p;
                    continue;
                }
                Vector3 goal;
                float speed = a.Speed;
                if (a == it)
                {
                    // IT chases the nearest person it's allowed to tag
                    Actor best = null; float bd = 1e9f;
                    foreach (var o in _actors) { if (o == a || o.Dancer || Time.unscaledTime < o.SafeUntil) continue; float d = (o.T.localPosition - p).sqrMagnitude; if (d < bd) { bd = d; best = o; } }
                    goal = best != null ? best.T.localPosition : Vector3.zero;
                    speed *= 1.12f;
                    if (best != null && bd < 1.3f * 1.3f) Tag(a, best);
                }
                else
                {
                    // runners keep away from IT and wander the plaza
                    Vector3 away = it != null ? p - it.T.localPosition : Vector3.zero; away.y = 0f;
                    if (it != null && away.magnitude < 9f) goal = p + away.normalized * 6f + Vector3.Cross(away.normalized, Vector3.up) * 3f;
                    else { if ((a.Goal - p).sqrMagnitude < 2f) a.Goal = new Vector3(Random.Range(-Half, Half), 0f, Random.Range(-Half, Half)); goal = a.Goal; speed *= 0.55f; }
                }
                goal.y = 1f;
                Vector3 dir = goal - p; dir.y = 0f;
                if (dir.sqrMagnitude > 0.01f)
                {
                    Vector3 step = dir.normalized * speed * dt;
                    p += step;
                    float lim = Half;
                    if (p.magnitude > lim) p = p.normalized * lim + Vector3.up * 0f;
                    a.T.localRotation = Quaternion.Slerp(a.T.localRotation, Quaternion.LookRotation(dir.normalized), 1f - Mathf.Exp(-10f * dt));
                }
                p.y = 1f;
                a.T.localPosition = p;
            }
            // the car drives round the block
            _carT += dt * 9f;
            float R = 30f, side = 2f * R, per = 4f * side;
            float s = _carT % per;
            int leg = (int)(s / side); float k = s - leg * side;
            Vector3 cp; float yaw;
            switch (leg)
            {
                case 0: cp = new Vector3(-R + k, 0f, -R - 2f); yaw = 90f; break;
                case 1: cp = new Vector3(R + 2f, 0f, -R + k); yaw = 0f; break;
                case 2: cp = new Vector3(R - k, 0f, R + 2f); yaw = -90f; break;
                default: cp = new Vector3(-R - 2f, 0f, R - k); yaw = 180f; break;
            }
            _car.localPosition = cp;
            _car.localRotation = Quaternion.Slerp(_car.localRotation, Quaternion.Euler(0f, yaw, 0f), 1f - Mathf.Exp(-8f * dt));
            // the crowd strolls
            for (int i = 0; i < _crowdN; i++)
            {
                Vector3 d = _crowdGoal[i] - _crowdPos[i];
                if (d.sqrMagnitude < 1f) { _crowdGoal[i] = CrowdSpot(); continue; }
                _crowdPos[i] += d.normalized * 1.6f * dt;
                _crowdYaw[i] = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
            }
        }

        private void Tag(Actor it, Actor victim)
        {
            it.It = false; victim.It = true;
            it.SafeUntil = Time.unscaledTime + 2.5f;
            // the new IT goes red; the old one gets a normal shirt colour back (their avatar's top follows these colours)
            var was = victim.Body.sharedMaterial;
            victim.Body.sharedMaterial = _red;
            it.Body.sharedMaterial = was != null && was != _red ? was : _shirts[Random.Range(0, _shirts.Length)];
            TagGame.Juice.Fx.Burst(victim.T.position, new Color(0.95f, 0.2f, 0.2f));
        }

        private void DrawCrowd()
        {
            var hb = HumanBake.Near;
            if (hb == null || _crowdPos == null) return;
            int pose = 1 + ((int)(Time.unscaledTime * 5f) & 3);
            Draw(hb.Skin[pose], _crowdSkin, -1);
            Draw(hb.Legs[pose], _crowdLegs, -1);
            Draw(hb.Hair[0, pose], _crowdHair, -1);
            for (int c = 0; c < _crowdTops.Length; c++) Draw(hb.Top[pose], _crowdTops[c], c);
        }

        private void Draw(Mesh mesh, Material mat, int topGroup)
        {
            if (mesh == null) return;
            int n = 0;
            for (int i = 0; i < _crowdN && n < _mBuf.Length; i++)
            {
                if (topGroup >= 0 && i % _crowdTops.Length != topGroup) continue;
                _mBuf[n++] = Matrix4x4.TRS(Stage + _crowdPos[i], Quaternion.Euler(0f, _crowdYaw[i], 0f), Vector3.one);
            }
            if (n == 0) return;
            var rp = new RenderParams(mat) { camera = _cam, shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off, receiveShadows = true };
            if (SystemInfo.supportsInstancing) Graphics.RenderMeshInstanced(rp, mesh, 0, _mBuf, n);
            else for (int i = 0; i < n; i++) Graphics.RenderMesh(rp, mesh, 0, _mBuf[i]);
        }

        private void OnDestroy()
        {
            if (_rt != null) { _rt.Release(); Destroy(_rt); }
            foreach (var m in _mats) if (m != null) Destroy(m);
            if (_root != null) Destroy(_root);
        }

        // ================================================================== helpers

        private static RectTransform New(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        private static void Stretch(RectTransform rt, float inset)
        {
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(inset, inset); rt.offsetMax = new Vector2(-inset, -inset);
        }

        private static TMP_Text Label(Transform parent, string s, float size, TextAlignmentOptions align, Color c, Vector2? offset = null)
        {
            var rt = New("Text", parent);
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(offset.HasValue ? offset.Value.x : 0f, offset.HasValue ? offset.Value.y : 0f);
            rt.offsetMax = new Vector2(-8f, offset.HasValue ? offset.Value.y : 0f);
            var t = rt.gameObject.AddComponent<TextMeshProUGUI>();
            t.text = s; t.fontSize = size; t.alignment = align; t.color = c; t.raycastTarget = false; t.richText = true;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            return t;
        }
    }
}
