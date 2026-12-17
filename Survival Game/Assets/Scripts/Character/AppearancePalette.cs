using UnityEngine;

namespace Stranded.Character
{
    /// All colour swatches the creator offers. Create via Assets > Create > Stranded > Appearance Palette.
    /// Colours MULTIPLY the material's texture, so white = "leave the original look".
    [CreateAssetMenu(menuName = "Stranded/Appearance Palette", fileName = "AppearancePalette")]
    public class AppearancePalette : ScriptableObject
    {
        public Color[] skinTints;
        public Color[] eyeColors;
        public Color[] hairColors;
        public Color[] outfitColors;

        private static Color Hex(string h) { ColorUtility.TryParseHtmlString(h, out Color c); return c; }

        // Called by the editor when the asset is first created: fills sensible defaults.
        private void Reset()
        {
            skinTints = new[] { Hex("#FFFFFF"), Hex("#FBEBDD"), Hex("#F0D2B8"), Hex("#D9AE8B"),
                                Hex("#B98562"), Hex("#8F5E41"), Hex("#66402C"), Hex("#46291C") };
            eyeColors = new[] { Hex("#5A3A1C"), Hex("#3A62A8"), Hex("#3F7A45"),
                                Hex("#8A8A8A"), Hex("#B87420"), Hex("#B01818") };
            hairColors = new[] { Hex("#1A1A1A"), Hex("#4A3220"), Hex("#7A5230"), Hex("#C9A25A"),
                                 Hex("#A3341C"), Hex("#9A9A9A"), Hex("#F2F2F2"), Hex("#5A1218") };
            outfitColors = new[] { Hex("#FFFFFF"), Hex("#8C8C8C"), Hex("#A32424"), Hex("#3F7A45"),
                                   Hex("#3A4F8C"), Hex("#A08A5A"), Hex("#5A4565"), Hex("#2A2A2A") };
        }
    }
}
