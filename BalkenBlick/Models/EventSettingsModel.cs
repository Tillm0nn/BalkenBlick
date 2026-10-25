using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace BalkenBlick.Models
{
    public class EventSettingsModel
    {
        public string EventName { get; set; } = "Neues Event";
        public string EventPath => Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
                    "BalkenBlick",
                    EventName
                );
    }
}
