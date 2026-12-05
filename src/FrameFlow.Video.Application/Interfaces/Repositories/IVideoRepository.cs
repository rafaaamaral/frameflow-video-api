using VideoEntity = FrameFlow.Video.Domain.Aggregates.Videos.Video;

namespace FrameFlow.Video.Application.Interfaces.Repositories
{
    public interface IVideoRepository
    {
        Task AdicionarAsync(VideoEntity video, CancellationToken cancellationToken);
    }
}
