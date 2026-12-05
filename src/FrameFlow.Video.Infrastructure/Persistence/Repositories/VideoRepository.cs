using FrameFlow.Video.Application.Interfaces.Repositories;
using FrameFlow.Video.Infrastructure.Persistence.Context;
using VideoEntity = FrameFlow.Video.Domain.Aggregates.Videos.Video;

namespace FrameFlow.Video.Infrastructure.Persistence.Repositories
{
    public class VideoRepository : IVideoRepository
    {
        private readonly AppDbContext _context;

        public VideoRepository(AppDbContext context)
        {
            _context = context;
        }

        public async Task AdicionarAsync(VideoEntity video, CancellationToken cancellationToken)
        {
            await _context.Videos.AddAsync(video, cancellationToken);
            await _context.SaveChangesAsync(cancellationToken);
        }
    }
}
