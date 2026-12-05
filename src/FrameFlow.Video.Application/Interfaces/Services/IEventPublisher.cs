namespace FrameFlow.Video.Application.Interfaces.Services
{
    public interface IEventPublisher
    {
        Task PublishAsync<T>(T evento, CancellationToken cancellationToken = default) where T : class;
    }
}
