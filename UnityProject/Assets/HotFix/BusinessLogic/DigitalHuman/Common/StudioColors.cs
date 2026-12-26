using UnityEngine;
namespace DigitalHuman {
    public static class StudioColors {
        public static Color Hex(string rgb) {
            ColorUtility.TryParseHtmlString("#"+rgb, out var c);
            return c;
        }
    }
}
