using System;
using System.Threading;
using System.Threading.Tasks;
using BalkenBlick.Services.Camera;

namespace BalkenBlick.Services;

public sealed class EventFrameStateLoadedEventArgs(int highestFrameNumber) : EventArgs
{
    public int HighestFrameNumber { get; } = highestFrameNumber;
}

public interface IEventFrameSessionService
{
    event EventHandler<EventFrameStateLoadedEventArgs>? FrameStateLoaded;

    Task OpenExistingEventAsync(string eventPath, CancellationToken cancellationToken = default);
}

public sealed class EventFrameSessionService : IEventFrameSessionService
{
    private readonly IEventService _eventService;
    private readonly IFramePersistenceService _framePersistenceService;
    private readonly IFrameIndexingService _frameIndexingService;
    private readonly IFramePipelineSerivce _framePipelineService;

    public EventFrameSessionService(
        IEventService eventService,
        IFramePersistenceService framePersistenceService,
        IFrameIndexingService frameIndexingService,
        IFramePipelineSerivce framePipelineService)
    {
        _eventService = eventService;
        _framePersistenceService = framePersistenceService;
        _frameIndexingService = frameIndexingService;
        _framePipelineService = framePipelineService;
    }

    public event EventHandler<EventFrameStateLoadedEventArgs>? FrameStateLoaded;

    public async Task OpenExistingEventAsync(
        string eventPath,
        CancellationToken cancellationToken = default)
    {
        await _framePipelineService.ExecuteWhenStoppedAsync(async () =>
        {
            await _eventService.LoadEventAsync(eventPath);
            var highestFrameNumber = await _framePersistenceService
                .PrepareEventAsync(eventPath, cancellationToken)
                .ConfigureAwait(false);
            _frameIndexingService.SetLastFrameNumber(highestFrameNumber);

            FrameStateLoaded?.Invoke(this, new EventFrameStateLoadedEventArgs(highestFrameNumber));
        }, cancellationToken).ConfigureAwait(false);
    }
}
