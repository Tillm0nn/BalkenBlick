using System;
using System.Collections.Generic;
using System.Text;

namespace BalkenBlick.Models
{
    public class CameraDeviceInfo
    {
        public int Index { get; set; }
        public string Name { get; set; } = string.Empty;
        public int Width { get; set; }
        public int Height { get; set; }
        public double Fps { get; set; }

        // Hilfsstring für die saubere Anzeige in der UI (ComboBox / ListBox)
        public string DisplayName => $"Kamera [Index {Index}]: {Width}x{Height} @ {Fps} FPS";
    }
}
