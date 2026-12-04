using System.Collections.Generic;
using UnityEngine;

namespace TagGame.Avatars
{
    /// <summary>
    /// The human body baked into single meshes for huge crowds (Mega Mode): the same body as everyone else, posed
    /// standing and at 4 points of a running stride, split into skin / top / legs / hair / eyes so each bot can have
    /// its own colours while thousands are drawn in a few GPU-instanced batches.
    /// </summary>
    public static class HumanBake
    {
        public const int Poses = 5;          // 0 standing, 1-4 running
        public const int HairStyles = 4;     // short, long, ponytail, curly

        public class Set
        {
            public Mesh[] Skin = new Mesh[Poses], Top = new Mesh[Poses], Legs = new Mesh[Poses], Eyes = new Mesh[Poses];
            public Mesh[,] Hair = new Mesh[HairStyles, Poses];
        }

        /// <summary>Close up (rounder, with faces) and far away (fewer triangles, no small bits).</summary>
        public static Set Near, Far;

        public static void Make(Material baseMat)
        {
            if (Near != null) return;
            Near = Bake(baseMat, 8, false);
            Far = Bake(baseMat, 5, true);
        }

        private static readonly int[] HairIds = { 1, 2, 3, 4 };

        private static Set Bake(Material baseMat, int sides, bool far)
        {
            var set = new Set();
            var look = new AvatarData { Top = "tshirt", Bottoms = "jeans", Shoes = "sneakers", Hat = "", Glasses = "", Accessory = "", Hair = 0, Build = 1, Height = 1f };
            var a = HumanAvatar.MakeLoose(look, sides, baseMat);
            for (int p = 0; p < Poses; p++)
            {
                Pose(a, p);
                set.Skin[p] = Combine(a, a.PartsOf(HumanAvatar.Cat.Skin), far, "Skin" + p);
                set.Top[p] = Combine(a, a.PartsOf(HumanAvatar.Cat.Top), far, "Top" + p);
                set.Legs[p] = Combine(a, a.PartsOf(HumanAvatar.Cat.Legs), far, "Legs" + p);
                set.Eyes[p] = far ? null : Combine(a, a.PartsOf(HumanAvatar.Cat.Eyes), false, "Eyes" + p);
            }
            Object.DestroyImmediate(a.gameObject);
            for (int h = 0; h < HairStyles; h++)
            {
                look.Hair = HairIds[h];
                var b = HumanAvatar.MakeLoose(look, sides, baseMat);
                for (int p = 0; p < Poses; p++)
                {
                    Pose(b, p);
                    set.Hair[h, p] = Combine(b, b.PartsOf(HumanAvatar.Cat.Hair), far, "Hair" + h + "_" + p);
                }
                Object.DestroyImmediate(b.gameObject);
            }
            return set;
        }

        private static void Pose(HumanAvatar a, int p)
        {
            if (p == 0) a.WalkPose(0f, 0f, 0f);
            else a.WalkPose((p - 1) * Mathf.PI * 0.5f + 0.4f, 5f, 0f);
        }

        private static Mesh Combine(HumanAvatar a, IEnumerable<Renderer> parts, bool skipSmall, string name)
        {
            var list = new List<CombineInstance>();
            Matrix4x4 toLocal = a.transform.worldToLocalMatrix;
            foreach (var r in parts)
            {
                var mf = r.GetComponent<MeshFilter>();
                if (mf == null || mf.sharedMesh == null) continue;
                if (skipSmall)
                {
                    Vector3 s = r.transform.lossyScale;
                    if (Mathf.Max(s.x, Mathf.Max(s.y, s.z)) < 0.07f) continue;
                }
                list.Add(new CombineInstance { mesh = mf.sharedMesh, transform = toLocal * r.transform.localToWorldMatrix });
            }
            var m = new Mesh { name = "Human_" + name };
            if (list.Count > 0) m.CombineMeshes(list.ToArray(), true, true);
            m.RecalculateBounds();
            m.UploadMeshData(true);
            return m;
        }
    }
}
