using CommunityToolkit.Mvvm.ComponentModel;
using System;
using System.Collections.Generic;
using System.Text;

namespace BalkenBlick.Models
{
    public partial class AttemptModel : ObservableObject
    {
        public int Id { get; set; }

        [ObservableProperty]
        private int _attemptNumber;

        [ObservableProperty]
        private DateTime _attemptTime;
    }
}
