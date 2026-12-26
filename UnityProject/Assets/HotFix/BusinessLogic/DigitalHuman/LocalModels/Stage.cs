using UnityEngine;
namespace DigitalHuman {
    public struct Stage {
        public string Name;
        public Color Hue, Key, Edge;
        public Stage(string name,string hue,string key,string edge) {
            Name=name; Hue=StudioColors.Hex(hue); Key=StudioColors.Hex(key); Edge=StudioColors.Hex(edge);
        }
    }
}
