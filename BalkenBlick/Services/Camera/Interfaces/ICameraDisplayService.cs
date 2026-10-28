using Avalonia.Media.Imaging;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Text;

namespace BalkenBlick.Services.Camera.Interfaces
{
    public interface ICameraDisplayService : INotifyPropertyChanged
    {
        Bitmap? CurrentUiFrame { get; }
        void UpdateUiFrame(Bitmap? newFrame);
    }
}
