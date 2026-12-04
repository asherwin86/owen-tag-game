using System;
using System.Collections.Generic;
using UnityEngine;

namespace TagGame.Avatars
{
    public enum Slot { Hat, Glasses, Top, Bottoms, Shoes, Accessory }

    /// <summary>Your character: body, hair and what you're wearing. Saved on the device and loaded next time.</summary>
    [Serializable]
    public class AvatarData
    {
        public int Skin = 2, Hair = 1, HairColor = 1, Build = 1;
        public float Height = 1f;
        public string Hat = "", Glasses = "", Top = "tshirt", Bottoms = "jeans", Shoes = "sneakers", Accessory = "";
        public int HatColor, TopColor = 1, BottomsColor, ShoesColor = 4, AccessoryColor;

        private const string Pref = "TagGame.Avatar";
        private static AvatarData _current;
        /// <summary>Fires whenever anything about your character changes.</summary>
        public static event Action Changed;

        public static AvatarData Current
        {
            get
            {
                if (_current != null) return _current;
                try { _current = JsonUtility.FromJson<AvatarData>(PlayerPrefs.GetString(Pref, "")); } catch (Exception) { }
                if (_current == null) _current = new AvatarData();
                return _current;
            }
        }

        public static void Save()
        {
            PlayerPrefs.SetString(Pref, JsonUtility.ToJson(Current));
            PlayerPrefs.Save();
        }

        /// <summary>Call after changing something: rebuilds your character everywhere.</summary>
        public static void Touch() { Save(); Changed?.Invoke(); }

        public string Get(Slot s)
        {
            switch (s)
            {
                case Slot.Hat: return Hat;
                case Slot.Glasses: return Glasses;
                case Slot.Top: return Top;
                case Slot.Bottoms: return Bottoms;
                case Slot.Shoes: return Shoes;
                default: return Accessory;
            }
        }

        public void Set(Slot s, string id)
        {
            id ??= "";
            switch (s)
            {
                case Slot.Hat: Hat = id; break;
                case Slot.Glasses: Glasses = id; break;
                case Slot.Top: Top = id; break;
                case Slot.Bottoms: Bottoms = id; break;
                case Slot.Shoes: Shoes = id; break;
                default: Accessory = id; break;
            }
        }

        public int GetColor(Slot s)
        {
            switch (s)
            {
                case Slot.Hat: return HatColor;
                case Slot.Top: return TopColor;
                case Slot.Bottoms: return BottomsColor;
                case Slot.Shoes: return ShoesColor;
                case Slot.Accessory: return AccessoryColor;
                default: return 0;
            }
        }

        public void SetColor(Slot s, int c)
        {
            c = ((c % Palette.Clothes.Length) + Palette.Clothes.Length) % Palette.Clothes.Length;
            switch (s)
            {
                case Slot.Hat: HatColor = c; break;
                case Slot.Top: TopColor = c; break;
                case Slot.Bottoms: BottomsColor = c; break;
                case Slot.Shoes: ShoesColor = c; break;
                case Slot.Accessory: AccessoryColor = c; break;
            }
        }

        /// <summary>A random everyday look that's always the same for the same name (bots, people without a saved look).</summary>
        public static AvatarData RandomFor(string seed)
        {
            int h = 17;
            foreach (char ch in seed ?? "") h = h * 31 + ch;
            var r = new System.Random(h);
            string[] tops = { "tshirt", "tshirt", "hoodie", "jacket", "tank", "jersey" };
            string[] bots = { "jeans", "jeans", "shorts", "tracks", "skirt" };
            string[] shoes = { "sneakers", "sneakers", "boots", "highs" };
            int[] hair = { 1, 1, 2, 3, 4, 5, 6 };
            int[] hairCol = { 0, 0, 1, 1, 2, 3, 4 };
            int[] legCol = { 0, 0, 2, 10, 11 };
            var d = new AvatarData
            {
                Skin = r.Next(Palette.Skin.Length), Hair = hair[r.Next(hair.Length)], HairColor = hairCol[r.Next(hairCol.Length)],
                Build = r.Next(3), Height = 0.94f + (float)r.NextDouble() * 0.12f,
                Top = tops[r.Next(tops.Length)], Bottoms = bots[r.Next(bots.Length)], Shoes = shoes[r.Next(shoes.Length)],
                TopColor = r.Next(Palette.Clothes.Length), BottomsColor = legCol[r.Next(legCol.Length)], ShoesColor = r.Next(Palette.Clothes.Length),
                Hat = r.Next(5) == 0 ? "cap" : "", Glasses = r.Next(6) == 0 ? "sunglasses" : "",
            };
            d.HatColor = r.Next(Palette.Clothes.Length);
            return d;
        }

        public Color SkinColor => Palette.Skin[Mathf.Clamp(Skin, 0, Palette.Skin.Length - 1)];
        public Color HairTint => Palette.Hair[Mathf.Clamp(HairColor, 0, Palette.Hair.Length - 1)];
        public Color ClothColor(Slot s) => Palette.Clothes[Mathf.Clamp(GetColor(s), 0, Palette.Clothes.Length - 1)];
    }

    public static class Palette
    {
        public static readonly Color[] Skin =
        {
            new Color(0.98f, 0.85f, 0.75f), new Color(0.93f, 0.76f, 0.63f), new Color(0.85f, 0.65f, 0.5f),
            new Color(0.72f, 0.52f, 0.38f), new Color(0.55f, 0.38f, 0.27f), new Color(0.38f, 0.26f, 0.19f),
        };
        public static readonly string[] SkinNames = { "Very light", "Light", "Medium", "Tan", "Brown", "Dark" };

        public static readonly Color[] Hair =
        {
            new Color(0.08f, 0.06f, 0.05f), new Color(0.3f, 0.19f, 0.1f), new Color(0.55f, 0.38f, 0.2f),
            new Color(0.85f, 0.7f, 0.42f), new Color(0.62f, 0.25f, 0.12f), new Color(0.75f, 0.75f, 0.75f),
            new Color(0.25f, 0.45f, 0.95f), new Color(0.95f, 0.35f, 0.65f),
        };
        public static readonly string[] HairColorNames = { "Black", "Dark brown", "Brown", "Blonde", "Ginger", "Grey", "Blue", "Pink" };
        public static readonly string[] HairNames = { "Bald", "Short", "Long", "Ponytail", "Curly", "Buzz cut", "Spiky" };
        public static readonly string[] BuildNames = { "Slim", "Average", "Strong" };

        public static readonly Color[] Clothes =
        {
            new Color(0.15f, 0.2f, 0.38f), new Color(0.92f, 0.92f, 0.92f), new Color(0.1f, 0.1f, 0.11f), new Color(0.8f, 0.15f, 0.15f),
            new Color(0.15f, 0.55f, 0.85f), new Color(0.2f, 0.65f, 0.3f), new Color(0.98f, 0.8f, 0.2f), new Color(0.95f, 0.5f, 0.15f),
            new Color(0.55f, 0.25f, 0.75f), new Color(0.95f, 0.45f, 0.65f), new Color(0.45f, 0.45f, 0.48f), new Color(0.55f, 0.4f, 0.25f),
        };
        public static readonly string[] ClothNames = { "Navy", "White", "Black", "Red", "Blue", "Green", "Yellow", "Orange", "Purple", "Pink", "Grey", "Tan" };
    }

    /// <summary>Everything you can wear.</summary>
    public static class Catalog
    {
        public class Item { public string Id, Name; public Slot Slot; public int Color; }

        public static readonly List<Item> All = new List<Item>
        {
            I("cap", "Baseball cap", Slot.Hat, 3), I("beanie", "Beanie", Slot.Hat, 5), I("cowboy", "Cowboy hat", Slot.Hat, 11),
            I("tophat", "Top hat", Slot.Hat, 2), I("crown", "Crown", Slot.Hat, 6), I("headphones", "Headphones", Slot.Hat, 2),

            I("sunglasses", "Sunglasses", Slot.Glasses), I("round", "Round glasses", Slot.Glasses), I("goggles", "Ski goggles", Slot.Glasses),

            I("tshirt", "T-shirt", Slot.Top, 1), I("hoodie", "Hoodie", Slot.Top, 10), I("jacket", "Jacket", Slot.Top, 2),
            I("tank", "Tank top", Slot.Top, 4), I("suit", "Suit", Slot.Top, 0), I("jersey", "Sports jersey", Slot.Top, 3),

            I("jeans", "Jeans", Slot.Bottoms, 0), I("shorts", "Shorts", Slot.Bottoms, 11), I("tracks", "Track pants", Slot.Bottoms, 2),
            I("skirt", "Skirt", Slot.Bottoms, 8),

            I("sneakers", "Sneakers", Slot.Shoes, 4), I("boots", "Boots", Slot.Shoes, 11), I("sandals", "Sandals", Slot.Shoes, 11),
            I("highs", "High-tops", Slot.Shoes, 3),

            I("watch", "Watch", Slot.Accessory, 10), I("backpack", "Backpack", Slot.Accessory, 7), I("cape", "Cape", Slot.Accessory, 3),
            I("scarf", "Scarf", Slot.Accessory, 5), I("chain", "Gold chain", Slot.Accessory, 6),
        };

        private static Item I(string id, string name, Slot s, int c = 0) => new Item { Id = id, Name = name, Slot = s, Color = c };

        public static Item Find(string id) => string.IsNullOrEmpty(id) ? null : All.Find(x => x.Id == id);
        public static List<Item> In(Slot s) => All.FindAll(x => x.Slot == s);
        public static string NameOf(string id) => Find(id)?.Name ?? "None";
        /// <summary>Hats, glasses and accessories can be taken off; you always wear a top, bottoms and shoes.</summary>
        public static bool Optional(Slot s) => s == Slot.Hat || s == Slot.Glasses || s == Slot.Accessory;
        public static readonly string[] SlotNames = { "Hat", "Glasses", "Top", "Bottoms", "Shoes", "Accessory" };
    }
}
