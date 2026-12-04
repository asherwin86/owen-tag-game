using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using UnityEngine.XR;
using TagGame.Gameplay;
using TagGame.Platform;

namespace TagGame.VR
{
    /// <summary>
    /// VR mode (Meta Quest). Your head moves the camera, your controllers are your hands (fingers curl with grip and
    /// trigger), you can walk around your room, and every menu floats in front of you with a laser pointer.
    /// Controls: left stick move (click to sprint), right stick snap-turn, right trigger fire/use, A dash,
    /// B use / tag, X next slot, hold Y tie laces, grip to grab, menu button pause. When you're IT, just touch people
    /// with your hands to tag them.
    /// </summary>
    public class VrRig : MonoBehaviour
    {
        public static VrRig I { get; private set; }
        public static bool Active { get; private set; }
        /// <summary>World positions of your hands (VR only).</summary>
        public static readonly Vector3[] Hands = new Vector3[2];
        public static readonly Quaternion[] HandRots = new Quaternion[2];
        public static readonly float[] Grip = new float[2], Trigger = new float[2];
        public static Vector3 HeadPos { get; private set; }
        public static Quaternion HeadRot { get; private set; } = Quaternion.identity;

        /// <summary>True if one of your hands is within r of a point (for tagging people by touching them).</summary>
        public static bool HandNear(Vector3 p, float r)
        {
            if (!Active) return false;
            return (Hands[0] - p).sqrMagnitude < r * r || (Hands[1] - p).sqrMagnitude < r * r;
        }

        /// <summary>True if one of your hands touches a standing body: within r sideways of its centre line, between its feet and the top of its head.</summary>
        public static bool HandTouches(Vector3 feet, float r, float height = 1.9f)
        {
            if (!Active) return false;
            for (int i = 0; i < 2; i++)
            {
                Vector3 h = Hands[i];
                if (h.y < feet.y - 0.1f || h.y > feet.y + height) continue;
                float dx = h.x - feet.x, dz = h.z - feet.z;
                if (dx * dx + dz * dz < r * r) return true;
            }
            return false;
        }

        private PlayerController _player;
        private Camera _cam;
        private FollowCamera _follow;
        private Transform _origin, _camParent;
        private float _yaw, _turnReady = 1f;
        private Vector3 _prevHeadXZ;
        private bool _havePrev;
        private VrHand[] _hands;
        private readonly List<XRInputSubsystem> _subs = new List<XRInputSubsystem>();
        private bool[] _prevA = new bool[8];

        private void Awake() { I = this; }

        private void OnEnable() { Application.onBeforeRender += BeforeRender; }
        private void OnDisable() { Application.onBeforeRender -= BeforeRender; }

        private void Update()
        {
            bool want = DeviceMode.IsVR;
            if (want && !Active) Enter();
            else if (!want && Active) Exit();
            if (!Active) return;
            ReadControls();
        }

        // ================================================================== enter / leave VR

        private void Enter()
        {
            _player = FindFirstObjectByType<PlayerController>();
            _cam = Camera.main;
            if (_player == null || _cam == null) return;
            Active = true;
            _follow = _cam.GetComponent<FollowCamera>();
            if (_follow != null) _follow.enabled = false;
            SubsystemManager.GetSubsystems(_subs);
            foreach (var s in _subs) s.TrySetTrackingOriginMode(TrackingOriginModeFlags.Floor);
            _origin = new GameObject("VR Origin").transform;
            _camParent = _cam.transform.parent;
            _cam.transform.SetParent(_origin, false);
            _cam.nearClipPlane = 0.05f;
            _yaw = _player.transform.eulerAngles.y;
            _havePrev = false;
            _hands = new[] { VrHand.Make(0), VrHand.Make(1) };
            gameObject.AddComponent<VrMenus>();
            // sharper in the middle, cheaper at the edges (Quest fixed foveated rendering)
            var disp = new List<XRDisplaySubsystem>();
            SubsystemManager.GetSubsystems(disp);
            foreach (var d in disp) { try { d.foveatedRenderingLevel = 0.5f; } catch (System.Exception) { } }
            SoftSun(true);
            Debug.Log("[Tag Game] VR mode on: " + SystemInfo.deviceModel);
        }

        private void Exit()
        {
            Active = false;
            if (_cam != null) _cam.transform.SetParent(_camParent, true);
            if (_follow != null) _follow.enabled = true;
            if (_origin != null) Destroy(_origin.gameObject);
            if (_hands != null) foreach (var h in _hands) if (h != null) Destroy(h.gameObject);
            var m = GetComponent<VrMenus>(); if (m != null) Destroy(m);
            SoftSun(false);
            PlayerController.ExternalMove = Vector2.zero; PlayerController.ExternalSprint = false;
        }

        // in a headset the sky's sun disc is a hard little white dot without the PC's glow, so make it a soft glowing sun
        private float _sunSize = -1f, _sunConv;
        private void SoftSun(bool on)
        {
            var sky = RenderSettings.skybox;
            if (sky == null || !sky.HasProperty("_SunSize")) return;
            if (on)
            {
                _sunSize = sky.GetFloat("_SunSize");
                _sunConv = sky.HasProperty("_SunSizeConvergence") ? sky.GetFloat("_SunSizeConvergence") : 5f;
                sky.SetFloat("_SunSize", 0.035f);
                if (sky.HasProperty("_SunSizeConvergence")) sky.SetFloat("_SunSizeConvergence", 1.6f);
            }
            else if (_sunSize >= 0f)
            {
                sky.SetFloat("_SunSize", _sunSize);
                if (sky.HasProperty("_SunSizeConvergence")) sky.SetFloat("_SunSizeConvergence", _sunConv);
            }
        }

        // ================================================================== tracking

        private static InputDevice Dev(XRNode n) => InputDevices.GetDeviceAtXRNode(n);

        private void LateUpdate() { if (Active) Track(); }
        private void BeforeRender() { if (Active) Track(); }

        private void Track()
        {
            if (_player == null || _origin == null) return;
            var head = Dev(XRNode.CenterEye);
            if (!head.isValid) head = Dev(XRNode.Head);
            head.TryGetFeatureValue(CommonUsages.devicePosition, out Vector3 hp);
            if (!head.TryGetFeatureValue(CommonUsages.deviceRotation, out Quaternion hr)) hr = Quaternion.identity;
            Quaternion R = Quaternion.Euler(0f, _yaw, 0f);
            // walking around your room moves you in the game too (and walls stop you)
            Vector3 hxz = new Vector3(hp.x, 0f, hp.z);
            if (_havePrev && Time.frameCount != _lastMoveFrame)
            {
                _lastMoveFrame = Time.frameCount;
                Vector3 d = R * (hxz - _prevHeadXZ);
                var cc = _player.Controller;
                if (cc != null && cc.enabled && d.sqrMagnitude > 0.000001f && d.sqrMagnitude < 1f && !_player.Frozen) cc.Move(d);
            }
            _prevHeadXZ = hxz; _havePrev = true;
            // the room follows your body: feet on the ground where the player is
            var c2 = _player.Controller;
            float feet = c2 != null ? _player.transform.position.y + c2.center.y - c2.height * 0.5f : _player.transform.position.y - 1f;
            Vector3 playerFeet = new Vector3(_player.transform.position.x, feet, _player.transform.position.z);
            _origin.SetPositionAndRotation(playerFeet - R * hxz, R);
            _cam.transform.localPosition = hp;
            _cam.transform.localRotation = hr;
            HeadPos = _cam.transform.position; HeadRot = _cam.transform.rotation;
            for (int i = 0; i < 2; i++)
            {
                var d = Dev(i == 0 ? XRNode.LeftHand : XRNode.RightHand);
                if (!d.isValid) continue;
                d.TryGetFeatureValue(CommonUsages.devicePosition, out Vector3 p);
                d.TryGetFeatureValue(CommonUsages.deviceRotation, out Quaternion q);
                d.TryGetFeatureValue(CommonUsages.grip, out float g);
                d.TryGetFeatureValue(CommonUsages.trigger, out float t);
                Hands[i] = _origin.TransformPoint(p); HandRots[i] = _origin.rotation * q; Grip[i] = g; Trigger[i] = t;
                if (_hands != null && _hands[i] != null) _hands[i].Pose(Hands[i], HandRots[i], g, t);
            }
        }
        private int _lastMoveFrame = -1;

        // ================================================================== buttons and sticks

        private bool Pressed(int slot, bool now) { bool was = _prevA[slot]; _prevA[slot] = now; return now && !was; }

        private void ReadControls()
        {
            var L = Dev(XRNode.LeftHand); var Rr = Dev(XRNode.RightHand);
            L.TryGetFeatureValue(CommonUsages.primary2DAxis, out Vector2 ls);
            Rr.TryGetFeatureValue(CommonUsages.primary2DAxis, out Vector2 rs);
            L.TryGetFeatureValue(CommonUsages.primary2DAxisClick, out bool lClick);
            L.TryGetFeatureValue(CommonUsages.primaryButton, out bool x);
            L.TryGetFeatureValue(CommonUsages.secondaryButton, out bool y);
            L.TryGetFeatureValue(CommonUsages.menuButton, out bool menu);
            Rr.TryGetFeatureValue(CommonUsages.primaryButton, out bool a);
            Rr.TryGetFeatureValue(CommonUsages.secondaryButton, out bool b);
            Rr.TryGetFeatureValue(CommonUsages.trigger, out float rt);

            PlayerController.ExternalMove = ls.sqrMagnitude > 0.02f ? ls : Vector2.zero;
            if (Pressed(0, lClick)) PlayerController.ExternalSprint = !PlayerController.ExternalSprint;
            if (ls.sqrMagnitude < 0.02f) PlayerController.ExternalSprint = false;
            if (Pressed(1, a)) PlayerController.ExternalDashFrame = Time.frameCount;

            // snap turn
            if (Mathf.Abs(rs.x) < 0.3f) _turnReady = 1f;
            else if (_turnReady > 0f && Mathf.Abs(rs.x) > 0.75f) { _yaw += rs.x > 0 ? 30f : -30f; _turnReady = 0f; }

            bool menusOpen = VrMenus.PointingAtMenu;
            TagGame.Mega.MegaPlayer.TouchFire = rt > 0.6f && !menusOpen;
            TagGame.Mega.MegaPlayer.TouchTie = y;
            if (Pressed(2, b)) { TagGame.Mega.MegaPlayer.TouchUseFrame = Time.frameCount; }
            if (Pressed(3, x)) TagGame.Mega.MegaPlayer.TouchSlotFrame = Time.frameCount;
            if (Pressed(4, menu)) Pause();
        }

        private static void Pause()
        {
            var mega = TagGame.Mega.MegaGame.I;
            if (mega != null && mega.Running) { mega.TogglePause(); return; }
            var tgm = FindFirstObjectByType<TagGameManager>();
            if (tgm != null) tgm.TogglePause();
        }
    }

    /// <summary>A VR hand: palm, four fingers and a thumb that curl when you squeeze the grip and trigger.</summary>
    public class VrHand : MonoBehaviour
    {
        private Transform[] _fingers;     // 0 thumb, 1 index, 2 middle, 3 ring, 4 little (each the first joint; second joint is its child)
        private int _side;
        public static Material Skin;

        public static VrHand Make(int side)
        {
            var root = new GameObject(side == 0 ? "Left Hand" : "Right Hand");
            var h = root.AddComponent<VrHand>();
            h._side = side;
            h.Build();
            return h;
        }

        private Transform Part(Transform parent, Vector3 lp, Vector3 ls, PrimitiveType t = PrimitiveType.Cube)
        {
            var g = GameObject.CreatePrimitive(t);
            var c = g.GetComponent<Collider>(); if (c != null) Destroy(c);
            g.transform.SetParent(parent, false);
            g.transform.localPosition = lp; g.transform.localScale = ls;
            var r = g.GetComponent<Renderer>();
            if (Skin == null)
            {
                var pr = FindFirstObjectByType<PlayerController>()?.GetComponent<Renderer>();
                Skin = pr != null ? new Material(pr.sharedMaterial) : new Material(Shader.Find("Universal Render Pipeline/Lit"));
                Skin.mainTexture = null; Skin.color = TagGame.Avatars.AvatarData.Current.SkinColor;
            }
            r.sharedMaterial = Skin;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return g.transform;
        }

        private void Build()
        {
            float s = _side == 0 ? -1f : 1f;
            var palm = Part(transform, new Vector3(0f, -0.01f, 0.02f), new Vector3(0.075f, 0.025f, 0.085f));
            _fingers = new Transform[5];
            for (int i = 1; i <= 4; i++)
            {
                var joint = new GameObject("Finger" + i).transform;
                joint.SetParent(transform, false);
                joint.localPosition = new Vector3((i - 2.5f) * 0.019f * s * -1f, -0.01f, 0.065f);
                float len = i == 2 ? 0.045f : (i == 4 ? 0.032f : 0.04f);
                Part(joint, new Vector3(0f, 0f, len * 0.5f), new Vector3(0.016f, 0.016f, len));
                var j2 = new GameObject("Tip").transform; j2.SetParent(joint, false); j2.localPosition = new Vector3(0f, 0f, len);
                Part(j2, new Vector3(0f, 0f, len * 0.4f), new Vector3(0.015f, 0.015f, len * 0.8f));
                _fingers[i] = joint;
            }
            var thumb = new GameObject("Thumb").transform;
            thumb.SetParent(transform, false);
            thumb.localPosition = new Vector3(0.04f * s * -1f * -1f, -0.012f, 0.02f);
            thumb.localRotation = Quaternion.Euler(0f, 40f * s * -1f * -1f, 0f);
            Part(thumb, new Vector3(0f, 0f, 0.022f), new Vector3(0.018f, 0.018f, 0.045f));
            _fingers[0] = thumb;
        }

        /// <summary>Moves the hand to the controller and curls the fingers: grip curls the last three, trigger the index.</summary>
        public void Pose(Vector3 pos, Quaternion rot, float grip, float trigger)
        {
            // the controller's grip pose is a little behind and above where your palm is
            transform.SetPositionAndRotation(pos + rot * new Vector3(0f, -0.02f, -0.04f), rot * Quaternion.Euler(20f, 0f, 0f));
            for (int i = 1; i <= 4; i++)
            {
                float curl = (i == 1 ? trigger : grip) * 80f;
                _fingers[i].localRotation = Quaternion.Euler(curl, 0f, 0f);
                if (_fingers[i].childCount > 1) _fingers[i].GetChild(1).localRotation = Quaternion.Euler(curl * 0.9f, 0f, 0f);
            }
            _fingers[0].localRotation = Quaternion.Euler(grip * 25f, (_side == 0 ? -1f : 1f) * (40f - grip * 30f), 0f);
        }
    }

    /// <summary>
    /// Menus in VR: every on-screen menu becomes a panel floating in front of you; point at buttons with the right
    /// controller's laser and pull the trigger to press them. The panels come back in front of you when you turn away.
    /// </summary>
    [DefaultExecutionOrder(200)]
    public class VrMenus : MonoBehaviour
    {
        public static bool PointingAtMenu { get; private set; }

        private class Panel { public Canvas C; public CanvasScaler Scaler; public bool ScalerWas; public Selectable[] Buttons; }
        private readonly List<Panel> _panels = new List<Panel>();
        private float _scanAt;
        private Vector3 _anchorPos; private float _anchorYaw; private bool _anchored;
        private Transform _laser, _dot;
        private bool _trigWas;
        private Selectable _hover;

        private const float Dist = 1.9f, Scale = 0.0011f;

        private void Start()
        {
            _laser = Prim(PrimitiveType.Cube, new Color(0.4f, 0.8f, 1f)).transform;
            _dot = Prim(PrimitiveType.Sphere, Color.white).transform;
            _dot.localScale = Vector3.one * 0.02f;
        }

        private GameObject Prim(PrimitiveType t, Color c)
        {
            var g = GameObject.CreatePrimitive(t);
            var col = g.GetComponent<Collider>(); if (col != null) Destroy(col);
            var pr = FindFirstObjectByType<PlayerController>()?.GetComponent<Renderer>();
            var m = pr != null ? new Material(pr.sharedMaterial) : new Material(Shader.Find("Universal Render Pipeline/Lit"));
            m.mainTexture = null; m.color = c;
            if (m.HasProperty("_EmissionColor")) { m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", c * 2f); }
            g.GetComponent<Renderer>().sharedMaterial = m;
            g.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return g;
        }

        private void OnDestroy()
        {
            foreach (var p in _panels)
            {
                if (p.C == null) continue;
                p.C.renderMode = RenderMode.ScreenSpaceOverlay;
                if (p.Scaler != null) p.Scaler.enabled = p.ScalerWas;
            }
            if (_laser != null) Destroy(_laser.gameObject);
            if (_dot != null) Destroy(_dot.gameObject);
            PointingAtMenu = false;
        }

        private void LateUpdate()
        {
            if (Time.unscaledTime >= _scanAt) { _scanAt = Time.unscaledTime + 0.5f; Scan(); }
            Place();
            Point();
        }

        private void Scan()
        {
            foreach (var c in FindObjectsByType<Canvas>(FindObjectsSortMode.None))
            {
                if (!c.isRootCanvas || c.renderMode != RenderMode.ScreenSpaceOverlay) continue;
                var p = new Panel { C = c, Scaler = c.GetComponent<CanvasScaler>() };
                if (p.Scaler != null) { p.ScalerWas = p.Scaler.enabled; p.Scaler.enabled = false; }
                c.renderMode = RenderMode.WorldSpace;
                c.worldCamera = Camera.main;
                var rt = (RectTransform)c.transform;
                rt.sizeDelta = new Vector2(1920f, 1080f);
                rt.localScale = Vector3.one * Scale;
                _panels.Add(p);
                _turning = true;     // a new menu: swing everything round in front of you
            }
            foreach (var p in _panels) if (p.C != null) p.Buttons = p.C.GetComponentsInChildren<Selectable>(false);
            _panels.RemoveAll(p => p.C == null);
        }

        private bool _turning;
        private void Place()
        {
            Vector3 head = VrRig.HeadPos;
            float yaw = VrRig.HeadRot.eulerAngles.y;
            float dt = Time.unscaledDeltaTime;
            if (!_anchored || (head - _anchorPos).sqrMagnitude > 6f * 6f)
            {
                _anchored = true; _anchorYaw = yaw; _anchorPos = head; _turning = false;
            }
            // menus walk with you (smoothly, so head bob doesn't shake them) ...
            _anchorPos = Vector3.Lerp(_anchorPos, head, 1f - Mathf.Exp(-14f * dt));
            // ... and swing round in front of you when you look well away, instead of jumping
            float off = Mathf.DeltaAngle(_anchorYaw, yaw);
            if (Mathf.Abs(off) > 35f) _turning = true;
            if (_turning)
            {
                _anchorYaw = Mathf.MoveTowardsAngle(_anchorYaw, yaw, Mathf.Max(90f, Mathf.Abs(off) * 4f) * dt);
                if (Mathf.Abs(Mathf.DeltaAngle(_anchorYaw, yaw)) < 2f) _turning = false;
            }
            Quaternion rot = Quaternion.Euler(0f, _anchorYaw, 0f);
            Vector3 centre = _anchorPos + rot * new Vector3(0f, -0.15f, Dist);
            foreach (var p in _panels)
            {
                if (p.C == null) continue;
                float push = p.C.sortingOrder * 0.002f;   // higher menus slightly closer, so they don't flicker into each other
                p.C.transform.SetPositionAndRotation(centre - rot * Vector3.forward * push, rot);
            }
        }

        private void Point()
        {
            Vector3 o = VrRig.Hands[1];
            Vector3 dir = VrRig.HandRots[1] * Quaternion.Euler(30f, 0f, 0f) * Vector3.forward;
            Selectable best = null; float bestT = 6f; Vector3 hitP = o + dir * 2f; bool anyPanel = false;
            foreach (var p in _panels)
            {
                if (p.C == null || !p.C.isActiveAndEnabled || p.Buttons == null) continue;
                var plane = new Plane(-p.C.transform.forward, p.C.transform.position);
                if (!plane.Raycast(new Ray(o, dir), out float t) || t > 6f) continue;
                Vector3 hit = o + dir * t;
                var crt = (RectTransform)p.C.transform;
                Vector2 lc = crt.InverseTransformPoint(hit);
                if (!crt.rect.Contains(lc)) continue;
                foreach (var b in p.Buttons)
                {
                    if (b == null || !b.IsInteractable() || !b.gameObject.activeInHierarchy) continue;
                    var brt = (RectTransform)b.transform;
                    Vector2 lb = brt.InverseTransformPoint(hit);
                    if (!brt.rect.Contains(lb)) continue;
                    if (t <= bestT + 0.01f) { bestT = t; best = b; hitP = hit; anyPanel = true; }
                }
            }
            PointingAtMenu = best != null;
            float len = best != null ? bestT : 1.2f;
            _laser.gameObject.SetActive(anyPanel || _panels.Exists(pp => pp.C != null && pp.C.isActiveAndEnabled && pp.Buttons != null && pp.Buttons.Length > 0));
            _laser.SetPositionAndRotation(o + dir * len * 0.5f, Quaternion.LookRotation(dir));
            _laser.localScale = new Vector3(0.004f, 0.004f, len);
            _dot.gameObject.SetActive(best != null);
            _dot.position = hitP;
            var es = EventSystem.current;
            if (best != _hover)
            {
                _hover = best;
                if (es != null) es.SetSelectedGameObject(best != null ? best.gameObject : null);
            }
            bool trig = VrRig.Trigger[1] > 0.6f;
            if (trig && !_trigWas && best != null && es != null)
            {
                var ev = new PointerEventData(es) { button = PointerEventData.InputButton.Left };
                ExecuteEvents.Execute(best.gameObject, ev, ExecuteEvents.pointerClickHandler);
                ExecuteEvents.Execute(best.gameObject, ev, ExecuteEvents.selectHandler);
            }
            _trigWas = trig;
        }
    }
}
