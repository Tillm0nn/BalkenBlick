using Avalonia.Media.Imaging;
using System;
using System.Collections.Generic;
using System.Text;
using BalkenBlick.Models;
using System.Threading.Channels;
using Microsoft.Extensions.DependencyInjection;

namespace BalkenBlick.Services.Camera;
public class UiUpdateModel
{
    Bitmap? UiBitmap;
    int FrameNumber;
}

public interface IDisplayService
{
    event EventHandler<UiUpdateModel>? UiUpdateModel;
}

public class DisplayService
{
    private readonly ChannelReader<FrameModel> _liveFramesFromIndexingChannelReader;
    public DisplayService(
        [FromKeyedServices("IndexingToDisplay")] ChannelReader<FrameModel> channelReader)
    {
        _liveFramesFromIndexingChannelReader = channelReader;
    }

    
}

