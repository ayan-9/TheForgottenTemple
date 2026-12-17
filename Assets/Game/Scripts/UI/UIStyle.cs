using UnityEngine;

namespace ForgottenTemple
{
    /// <summary>Mood-board palette and shared UI resources (fonts/sprites are loaded from Resources).</summary>
    public static class UIStyle
    {
        public static readonly Color DarkBg = Hex("141414");
        public static readonly Color MossSlate = Hex("3A403D");
        public static readonly Color Bronze = Hex("B8860B");
        public static readonly Color Gold = Hex("E8B84A");
        public static readonly Color Amber = Hex("FF7B29");
        public static readonly Color Cyan = Hex("00E5FF");
        public static readonly Color Crimson = Hex("D90429");
        public static readonly Color Parchment = Hex("E9D8B4");

        static Font heading, body;
        static Sprite white;

        public static Font HeadingFont
        {
            get
            {
                if (heading == null) heading = Resources.Load<Font>("Fonts/Cinzel");
                if (heading == null) heading = BodyFont;
                return heading;
            }
        }

        public static Font BodyFont
        {
            get
            {
                if (body == null) body = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                return body;
            }
        }

        public static Sprite WhiteSprite
        {
            get
            {
                if (white == null)
                {
                    var tex = Texture2D.whiteTexture;
                    white = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f));
                }
                return white;
            }
        }

        public static Color Hex(string hex)
        {
            ColorUtility.TryParseHtmlString("#" + hex, out var c);
            return c;
        }
    }
}
