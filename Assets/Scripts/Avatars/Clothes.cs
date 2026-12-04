using System;
using UnityEngine;

namespace TagGame.Avatars
{
    /// <summary>The bones clothes hang on. A full body uses the avatar's skeleton; the wardrobe racks use a few loose
    /// bones so the same code builds a shirt on a hanger or a pair of shoes on a shelf.</summary>
    public class Rig
    {
        public Transform Hips, Spine, Chest, Neck, Head, LUpperArm, RUpperArm, LLowerArm, RLowerArm,
                         LUpperLeg, RUpperLeg, LLowerLeg, RLowerLeg, LFoot, RFoot;
        public float W = 1f;
        /// <summary>(bone, shape, local position, scale, colour, rotation, is it on the head) → the new part.</summary>
        public Func<Transform, PrimitiveType, Vector3, Vector3, Color, Vector3?, bool, Transform> Part;

        public static Rig Of(HumanAvatar a, float w)
        {
            var r = new Rig
            {
                Hips = a.Hips, Spine = a.Chest.parent, Chest = a.Chest, Neck = a.Neck, Head = a.Head,
                LUpperArm = a.LUpperArm, RUpperArm = a.RUpperArm, LLowerArm = a.LLowerArm, RLowerArm = a.RLowerArm,
                LUpperLeg = a.LUpperLeg, RUpperLeg = a.RUpperLeg, LLowerLeg = a.LLowerLeg, RLowerLeg = a.RLowerLeg,
                LFoot = a.LFoot, RFoot = a.RFoot, W = w,
            };
            r.Part = (bone, type, pos, scale, c, euler, head) => a.Part(bone, type, pos, scale, c, euler, head ? a.HeadGroup : null);
            return r;
        }
    }

    public static class Clothes
    {
        private const float UA = 0.29f, LA = 0.26f, UL = 0.43f, LL = 0.40f;

        public static void Dress(HumanAvatar a, AvatarData d)
        {
            float w = d.Build == 0 ? 0.88f : (d.Build == 2 ? 1.14f : 1f);
            var rig = Rig.Of(a, w);
            foreach (Slot s in Enum.GetValues(typeof(Slot)))
            {
                string id = d.Get(s);
                a.CurrentCat = s == Slot.Top ? HumanAvatar.Cat.Top : (s == Slot.Bottoms || s == Slot.Shoes ? HumanAvatar.Cat.Legs : HumanAvatar.Cat.Extra);
                if (!string.IsNullOrEmpty(id)) Build(rig, s, id, d.ClothColor(s));
            }
            a.CurrentCat = HumanAvatar.Cat.Skin;
        }

        private static Transform Limb(Rig r, Transform bone, float length, float rTop, float rBot, Color c, float start = 0f)
        {
            float rad = (rTop + rBot) * 0.5f;
            float len = Mathf.Max(length - start, rad * 2f);
            return r.Part(bone, PrimitiveType.Capsule, new Vector3(0f, -start - len * 0.5f, 0f), new Vector3(rad * 2f, len * 0.5f, rad * 2f), c, null, false);
        }

        private static Color Darker(Color c, float k = 0.7f) => new Color(c.r * k, c.g * k, c.b * k, 1f);
        private static readonly Color Gold = new Color(0.95f, 0.75f, 0.2f), Black = new Color(0.06f, 0.06f, 0.07f), White = new Color(0.95f, 0.95f, 0.95f);

        /// <summary>Builds one item on the rig.</summary>
        public static void Build(Rig r, Slot slot, string id, Color c)
        {
            float w = r.W;
            switch (slot)
            {
                // ------------------------------------------------------------ tops
                case Slot.Top:
                    if (r.Spine == null || r.Chest == null) return;
                    r.Part(r.Spine, PrimitiveType.Capsule, new Vector3(0f, 0.06f, 0f), new Vector3(0.31f * w, 0.15f, 0.21f), c, null, false);
                    r.Part(r.Chest, PrimitiveType.Capsule, new Vector3(0f, 0.08f, 0f), new Vector3(0.36f * w, 0.16f, 0.225f), c, null, false);
                    if (id != "tank") r.Part(r.Chest, PrimitiveType.Sphere, new Vector3(0f, 0.15f, 0f), new Vector3(0.42f * w, 0.11f, 0.195f), c, null, false);
                    bool longSleeves = id == "hoodie" || id == "jacket" || id == "suit";
                    if (id != "tank" && r.LUpperArm != null)
                        for (int s = 0; s < 2; s++)
                        {
                            var ua = s == 0 ? r.LUpperArm : r.RUpperArm; var la = s == 0 ? r.LLowerArm : r.RLowerArm;
                            if (longSleeves) { Limb(r, ua, UA, 0.06f * w, 0.05f * w, c); if (la != null) Limb(r, la, LA - 0.02f, 0.049f * w, 0.04f, c); }
                            else Limb(r, ua, 0.15f, 0.062f * w, 0.056f * w, c);
                        }
                    switch (id)
                    {
                        case "hoodie":
                            r.Part(r.Chest, PrimitiveType.Sphere, new Vector3(0f, 0.21f, -0.1f), new Vector3(0.22f, 0.13f, 0.12f), c, null, false);
                            r.Part(r.Spine, PrimitiveType.Cube, new Vector3(0f, 0.02f, 0.1f), new Vector3(0.18f * w, 0.09f, 0.02f), Darker(c), null, false);
                            for (int s = -1; s <= 1; s += 2) r.Part(r.Chest, PrimitiveType.Capsule, new Vector3(0.03f * s, 0.05f, 0.112f), new Vector3(0.008f, 0.06f, 0.008f), White, null, false);
                            break;
                        case "jacket":
                            r.Part(r.Chest, PrimitiveType.Cube, new Vector3(0f, 0.0f, 0.112f), new Vector3(0.012f, 0.42f, 0.01f), Gold, null, false);
                            r.Part(r.Chest, PrimitiveType.Cube, new Vector3(0f, 0.2f, 0.02f), new Vector3(0.2f, 0.05f, 0.2f), Darker(c), null, false);
                            break;
                        case "suit":
                            r.Part(r.Chest, PrimitiveType.Cube, new Vector3(0f, 0.12f, 0.108f), new Vector3(0.09f, 0.16f, 0.01f), White, new Vector3(0f, 0f, 0f), false);
                            r.Part(r.Chest, PrimitiveType.Cube, new Vector3(0f, 0.06f, 0.115f), new Vector3(0.03f, 0.2f, 0.008f), new Color(0.75f, 0.1f, 0.12f), null, false);
                            for (int s = -1; s <= 1; s += 2) r.Part(r.Chest, PrimitiveType.Cube, new Vector3(0.06f * s, 0.12f, 0.112f), new Vector3(0.05f, 0.18f, 0.01f), Darker(c, 0.8f), new Vector3(0f, 0f, -18f * s), false);
                            break;
                        case "jersey":
                            r.Part(r.Chest, PrimitiveType.Cube, new Vector3(0f, 0.06f, 0.112f), new Vector3(0.24f * w, 0.035f, 0.008f), White, null, false);
                            r.Part(r.Chest, PrimitiveType.Cube, new Vector3(0f, 0.0f, 0.112f), new Vector3(0.24f * w, 0.035f, 0.008f), White, null, false);
                            break;
                    }
                    break;

                // ------------------------------------------------------------ bottoms
                case Slot.Bottoms:
                    if (r.Hips == null) return;
                    r.Part(r.Hips, PrimitiveType.Sphere, new Vector3(0f, 0.02f, 0f), new Vector3(0.35f * w, 0.215f, 0.225f), c, null, false);
                    r.Part(r.Hips, PrimitiveType.Cylinder, new Vector3(0f, 0.09f, 0f), new Vector3(0.31f * w, 0.02f, 0.21f), Darker(c, 0.55f), null, false); // waistband
                    if (id == "skirt")
                    {
                        r.Part(r.Hips, PrimitiveType.Cylinder, new Vector3(0f, -0.13f, 0f), new Vector3(0.42f * w, 0.14f, 0.32f), c, null, false);
                        break;
                    }
                    if (r.LUpperLeg == null) break;
                    for (int s = 0; s < 2; s++)
                    {
                        var ul = s == 0 ? r.LUpperLeg : r.RUpperLeg; var ll = s == 0 ? r.LLowerLeg : r.RLowerLeg;
                        if (id == "shorts") { Limb(r, ul, 0.27f, 0.088f * w, 0.078f * w, c); continue; }
                        Limb(r, ul, UL, 0.087f * w, 0.066f * w, c);
                        if (ll != null) Limb(r, ll, LL - 0.04f, 0.063f * w, 0.05f, c);
                        if (id == "tracks")
                        {
                            float side = s == 0 ? -1f : 1f;
                            r.Part(ul, PrimitiveType.Cube, new Vector3(0.075f * w * side, -UL * 0.5f, 0f), new Vector3(0.01f, UL * 0.95f, 0.02f), White, null, false);
                            if (ll != null) r.Part(ll, PrimitiveType.Cube, new Vector3(0.058f * w * side, -LL * 0.45f, 0f), new Vector3(0.01f, LL * 0.85f, 0.02f), White, null, false);
                        }
                        if (id == "jeans" && ll != null) r.Part(ll, PrimitiveType.Cylinder, new Vector3(0f, -LL + 0.06f, 0f), new Vector3(0.118f * w, 0.012f, 0.118f * w), Darker(c, 0.8f), null, false);
                    }
                    break;

                // ------------------------------------------------------------ shoes
                case Slot.Shoes:
                    if (r.LFoot == null) return;
                    for (int s = 0; s < 2; s++)
                    {
                        var ft = s == 0 ? r.LFoot : r.RFoot; var ll = s == 0 ? r.LLowerLeg : r.RLowerLeg;
                        switch (id)
                        {
                            case "sandals":
                                r.Part(ft, PrimitiveType.Cube, new Vector3(0f, -0.05f, 0.055f), new Vector3(0.095f, 0.018f, 0.25f), c, null, false);
                                r.Part(ft, PrimitiveType.Cube, new Vector3(0f, -0.028f, 0.09f), new Vector3(0.1f, 0.012f, 0.03f), Darker(c), null, false);
                                break;
                            default:
                                r.Part(ft, PrimitiveType.Capsule, new Vector3(0f, -0.025f, 0.06f), new Vector3(0.105f, 0.13f, 0.08f), c, new Vector3(90f, 0f, 0f), false);
                                r.Part(ft, PrimitiveType.Cube, new Vector3(0f, -0.05f, 0.06f), new Vector3(0.11f, 0.022f, 0.27f), id == "boots" ? Darker(c, 0.5f) : White, null, false);
                                if (id == "boots" && ll != null) r.Part(ll, PrimitiveType.Cylinder, new Vector3(0f, -LL + 0.09f, 0f), new Vector3(0.115f, 0.09f, 0.115f), c, null, false);
                                if (id == "highs" && ll != null) r.Part(ll, PrimitiveType.Cylinder, new Vector3(0f, -LL + 0.04f, 0f), new Vector3(0.108f, 0.05f, 0.108f), c, null, false);
                                if (id == "highs") r.Part(ft, PrimitiveType.Cube, new Vector3(0.054f * (s == 0 ? -1f : 1f), -0.03f, 0.04f), new Vector3(0.006f, 0.04f, 0.12f), White, null, false);
                                break;
                        }
                    }
                    break;

                // ------------------------------------------------------------ hats
                case Slot.Hat:
                    if (r.Head == null) return;
                    var hd = r.Head;
                    switch (id)
                    {
                        case "cap":
                            r.Part(hd, PrimitiveType.Sphere, new Vector3(0f, 0.17f, -0.005f), new Vector3(0.212f, 0.15f, 0.228f), c, null, true);
                            r.Part(hd, PrimitiveType.Cube, new Vector3(0f, 0.165f, 0.13f), new Vector3(0.17f, 0.012f, 0.12f), Darker(c), new Vector3(-8f, 0f, 0f), true);
                            break;
                        case "beanie":
                            r.Part(hd, PrimitiveType.Sphere, new Vector3(0f, 0.18f, -0.01f), new Vector3(0.215f, 0.2f, 0.23f), c, null, true);
                            r.Part(hd, PrimitiveType.Cylinder, new Vector3(0f, 0.16f, -0.008f), new Vector3(0.22f, 0.025f, 0.235f), Darker(c), null, true);
                            r.Part(hd, PrimitiveType.Sphere, new Vector3(0f, 0.29f, -0.01f), Vector3.one * 0.06f, White, null, true);
                            break;
                        case "cowboy":
                            r.Part(hd, PrimitiveType.Cylinder, new Vector3(0f, 0.18f, 0f), new Vector3(0.44f, 0.008f, 0.4f), c, null, true);
                            r.Part(hd, PrimitiveType.Sphere, new Vector3(0f, 0.23f, -0.005f), new Vector3(0.2f, 0.17f, 0.23f), c, null, true);
                            r.Part(hd, PrimitiveType.Cylinder, new Vector3(0f, 0.2f, 0f), new Vector3(0.205f, 0.015f, 0.235f), Darker(c, 0.4f), null, true);
                            break;
                        case "tophat":
                            r.Part(hd, PrimitiveType.Cylinder, new Vector3(0f, 0.19f, 0f), new Vector3(0.32f, 0.008f, 0.32f), c, null, true);
                            r.Part(hd, PrimitiveType.Cylinder, new Vector3(0f, 0.3f, 0f), new Vector3(0.19f, 0.11f, 0.2f), c, null, true);
                            r.Part(hd, PrimitiveType.Cylinder, new Vector3(0f, 0.215f, 0f), new Vector3(0.195f, 0.02f, 0.205f), new Color(0.7f, 0.1f, 0.1f), null, true);
                            break;
                        case "crown":
                            r.Part(hd, PrimitiveType.Cylinder, new Vector3(0f, 0.22f, 0f), new Vector3(0.2f, 0.035f, 0.21f), Gold, null, true);
                            for (int i = 0; i < 6; i++)
                            {
                                float a = i / 6f * Mathf.PI * 2f;
                                r.Part(hd, PrimitiveType.Cube, new Vector3(Mathf.Sin(a) * 0.095f, 0.27f, Mathf.Cos(a) * 0.1f), new Vector3(0.035f, 0.035f, 0.035f), Gold, new Vector3(45f, a * Mathf.Rad2Deg, 45f), true);
                            }
                            r.Part(hd, PrimitiveType.Sphere, new Vector3(0f, 0.22f, 0.105f), Vector3.one * 0.025f, new Color(0.85f, 0.1f, 0.2f), null, true);
                            break;
                        case "headphones":
                            r.Part(hd, PrimitiveType.Cube, new Vector3(0f, 0.235f, 0f), new Vector3(0.2f, 0.018f, 0.035f), c, null, true);
                            for (int s = -1; s <= 1; s += 2)
                            {
                                r.Part(hd, PrimitiveType.Cube, new Vector3(0.1f * s, 0.18f, 0f), new Vector3(0.015f, 0.1f, 0.03f), c, new Vector3(0f, 0f, 12f * s), true);
                                r.Part(hd, PrimitiveType.Cylinder, new Vector3(0.105f * s, 0.11f, 0f), new Vector3(0.075f, 0.02f, 0.085f), Darker(c, 0.6f), new Vector3(0f, 0f, 90f), true);
                            }
                            break;
                    }
                    break;

                // ------------------------------------------------------------ glasses
                case Slot.Glasses:
                    if (r.Head == null) return;
                    var g = r.Head;
                    switch (id)
                    {
                        case "sunglasses":
                            for (int s = -1; s <= 1; s += 2) r.Part(g, PrimitiveType.Cube, new Vector3(0.043f * s, 0.12f, 0.108f), new Vector3(0.055f, 0.032f, 0.008f), Black, null, true);
                            r.Part(g, PrimitiveType.Cube, new Vector3(0f, 0.128f, 0.108f), new Vector3(0.12f, 0.006f, 0.006f), Black, null, true);
                            for (int s = -1; s <= 1; s += 2) r.Part(g, PrimitiveType.Cube, new Vector3(0.093f * s, 0.125f, 0.05f), new Vector3(0.005f, 0.006f, 0.11f), Black, null, true);
                            break;
                        case "round":
                            for (int s = -1; s <= 1; s += 2) r.Part(g, PrimitiveType.Cylinder, new Vector3(0.043f * s, 0.12f, 0.106f), new Vector3(0.048f, 0.003f, 0.048f), new Color(0.35f, 0.25f, 0.15f), new Vector3(90f, 0f, 0f), true);
                            r.Part(g, PrimitiveType.Cube, new Vector3(0f, 0.124f, 0.108f), new Vector3(0.04f, 0.005f, 0.005f), new Color(0.35f, 0.25f, 0.15f), null, true);
                            for (int s = -1; s <= 1; s += 2) r.Part(g, PrimitiveType.Cube, new Vector3(0.09f * s, 0.122f, 0.05f), new Vector3(0.004f, 0.005f, 0.11f), new Color(0.35f, 0.25f, 0.15f), null, true);
                            break;
                        case "goggles":
                            r.Part(g, PrimitiveType.Cube, new Vector3(0f, 0.125f, 0.105f), new Vector3(0.15f, 0.055f, 0.025f), new Color(0.98f, 0.55f, 0.1f), null, true);
                            r.Part(g, PrimitiveType.Cylinder, new Vector3(0f, 0.125f, -0.005f), new Vector3(0.205f, 0.015f, 0.225f), Black, null, true);
                            break;
                    }
                    break;

                // ------------------------------------------------------------ accessories
                case Slot.Accessory:
                    switch (id)
                    {
                        case "watch":
                            if (r.LLowerArm == null) return;
                            r.Part(r.LLowerArm, PrimitiveType.Cylinder, new Vector3(0f, -LA + 0.035f, 0f), new Vector3(0.074f, 0.014f, 0.074f), Darker(c, 0.5f), null, false);
                            r.Part(r.LLowerArm, PrimitiveType.Cylinder, new Vector3(-0.035f, -LA + 0.035f, 0f), new Vector3(0.04f, 0.006f, 0.04f), c, new Vector3(0f, 0f, 90f), false);
                            break;
                        case "backpack":
                            if (r.Chest == null) return;
                            r.Part(r.Chest, PrimitiveType.Cube, new Vector3(0f, 0.02f, -0.16f), new Vector3(0.3f * w, 0.36f, 0.13f), c, null, false);
                            r.Part(r.Chest, PrimitiveType.Cube, new Vector3(0f, -0.05f, -0.235f), new Vector3(0.22f * w, 0.14f, 0.03f), Darker(c), null, false);
                            for (int s = -1; s <= 1; s += 2) r.Part(r.Chest, PrimitiveType.Cube, new Vector3(0.09f * s * w, 0.08f, 0.0f), new Vector3(0.035f, 0.3f, 0.235f), Darker(c, 0.5f), null, false);
                            break;
                        case "cape":
                            if (r.Chest == null) return;
                            r.Part(r.Chest, PrimitiveType.Cube, new Vector3(0f, -0.25f, -0.135f), new Vector3(0.46f * w, 0.85f, 0.015f), c, new Vector3(-6f, 0f, 0f), false);
                            r.Part(r.Chest, PrimitiveType.Cylinder, new Vector3(0f, 0.2f, 0f), new Vector3(0.24f, 0.015f, 0.24f), Gold, null, false);
                            break;
                        case "scarf":
                            if (r.Neck == null) return;
                            r.Part(r.Neck, PrimitiveType.Cylinder, new Vector3(0f, 0.0f, 0f), new Vector3(0.16f, 0.04f, 0.16f), c, null, true);
                            if (r.Chest != null) r.Part(r.Chest, PrimitiveType.Cube, new Vector3(0.05f, 0.08f, 0.12f), new Vector3(0.06f, 0.24f, 0.02f), c, new Vector3(0f, 0f, 6f), false);
                            break;
                        case "chain":
                            if (r.Chest == null) return;
                            r.Part(r.Chest, PrimitiveType.Cylinder, new Vector3(0f, 0.18f, 0.03f), new Vector3(0.19f, 0.004f, 0.2f), Gold, new Vector3(25f, 0f, 0f), false);
                            r.Part(r.Chest, PrimitiveType.Sphere, new Vector3(0f, 0.1f, 0.115f), Vector3.one * 0.035f, Gold, null, false);
                            break;
                    }
                    break;
            }
        }

        /// <summary>A loose copy of one item (for the wardrobe racks), built on a few bones laid out like a body.</summary>
        public static GameObject DisplayModel(Slot slot, string id, Color c, Material baseMat)
        {
            var root = new GameObject("Item_" + id);
            var mats = new System.Collections.Generic.Dictionary<Color, Material>();
            Transform B(string n, Transform p, Vector3 lp) { var t = new GameObject(n).transform; t.SetParent(p, false); t.localPosition = lp; return t; }
            var r = new Rig { W = 1f };
            r.Part = (bone, type, pos, scale, col, euler, head) =>
            {
                var go = GameObject.CreatePrimitive(type);
                var cl = go.GetComponent<Collider>(); if (cl != null) UnityEngine.Object.DestroyImmediate(cl);
                go.transform.SetParent(bone, false);
                go.transform.localPosition = pos; go.transform.localScale = scale;
                if (euler.HasValue) go.transform.localRotation = Quaternion.Euler(euler.Value);
                if (!mats.TryGetValue(col, out var m))
                {
                    m = baseMat != null ? new Material(baseMat) : new Material(Shader.Find("Universal Render Pipeline/Lit"));
                    m.mainTexture = null; m.color = col; mats[col] = m;
                }
                go.GetComponent<Renderer>().sharedMaterial = m;
                return go.transform;
            };
            // a body-shaped set of bones centred on the item, so it sits nicely on a shelf/hanger
            var t = root.transform;
            switch (slot)
            {
                case Slot.Hat: case Slot.Glasses:
                    r.Head = B("Head", t, new Vector3(0f, slot == Slot.Hat ? -0.2f : -0.12f, 0f)); break;
                case Slot.Top:
                    r.Hips = B("Hips", t, new Vector3(0f, -0.3f, 0f)); r.Spine = B("Spine", r.Hips, new Vector3(0f, 0.12f, 0f));
                    r.Chest = B("Chest", r.Spine, new Vector3(0f, 0.17f, 0f)); r.Neck = B("Neck", r.Chest, new Vector3(0f, 0.22f, 0f));
                    r.LUpperArm = B("LUA", r.Chest, new Vector3(-0.19f, 0.17f, 0f)); r.RUpperArm = B("RUA", r.Chest, new Vector3(0.19f, 0.17f, 0f));
                    r.LUpperArm.localRotation = Quaternion.Euler(0f, 0f, -12f); r.RUpperArm.localRotation = Quaternion.Euler(0f, 0f, 12f);
                    r.LLowerArm = B("LLA", r.LUpperArm, new Vector3(0f, -UA, 0f)); r.RLowerArm = B("RLA", r.RUpperArm, new Vector3(0f, -UA, 0f));
                    break;
                case Slot.Bottoms:
                    r.Hips = B("Hips", t, new Vector3(0f, 0.42f, 0f));
                    r.LUpperLeg = B("LUL", r.Hips, new Vector3(-0.095f, -0.04f, 0f)); r.RUpperLeg = B("RUL", r.Hips, new Vector3(0.095f, -0.04f, 0f));
                    r.LLowerLeg = B("LLL", r.LUpperLeg, new Vector3(0f, -UL, 0f)); r.RLowerLeg = B("RLL", r.RUpperLeg, new Vector3(0f, -UL, 0f));
                    break;
                case Slot.Shoes:
                    r.LFoot = B("LF", t, new Vector3(-0.07f, 0.075f, -0.06f)); r.RFoot = B("RF", t, new Vector3(0.07f, 0.075f, -0.06f));
                    r.LLowerLeg = B("LLL", r.LFoot, new Vector3(0f, LL, 0f)); r.RLowerLeg = B("RLL", r.RFoot, new Vector3(0f, LL, 0f));
                    // boots/high-tops build their tops on the lower legs: move those bones so the tops sit on the shoes
                    r.LLowerLeg.SetParent(t, true); r.RLowerLeg.SetParent(t, true);
                    break;
                case Slot.Accessory:
                    r.Chest = B("Chest", t, new Vector3(0f, -0.1f, 0f)); r.Neck = B("Neck", r.Chest, new Vector3(0f, 0.22f, 0f));
                    r.LLowerArm = B("LLA", t, new Vector3(0f, LA - 0.035f, 0f));
                    break;
            }
            Build(r, slot, id, c);
            return root;
        }
    }
}
