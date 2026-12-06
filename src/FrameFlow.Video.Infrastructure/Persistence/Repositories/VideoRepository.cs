using FrameFlow.Video.Application.Interfaces.Repositories;
using FrameFlow.Video.Infrastructure.Persistence.Context;
using Microsoft.EntityFrameworkCore;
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

        public async Task<VideoEntity?> ObterPorUniqueCodesAsync(Guid videoUniqueCode, Guid usuarioUniqueCode, CancellationToken cancellationToken)
        {
            return await _context.Videos
                .FirstOrDefaultAsync(v => v.UniqueCode == videoUniqueCode && v.UsuarioUniqueCode == usuarioUniqueCode, cancellationToken);
        }

        public async Task AtualizarAsync(VideoEntity video, CancellationToken cancellationToken)
        {
            _context.Videos.Update(video);
            await _context.SaveChangesAsync(cancellationToken);
        }

        public async Task<IReadOnlyList<VideoEntity>> ListarPorUsuarioAsync(Guid usuarioUniqueCode, CancellationToken cancellationToken)
        {
            return await _context.Videos
                .AsNoTracking()
                .Where(v => v.UsuarioUniqueCode == usuarioUniqueCode)
                .OrderByDescending(v => v.DataCriacao)
                .ToListAsync(cancellationToken);
        }

        public async Task<VideoEntity?> ObterParaConsultaPorUniqueCodesAsync(Guid videoUniqueCode, Guid usuarioUniqueCode, CancellationToken cancellationToken)
        {
            return await _context.Videos
                .AsNoTracking()
                .FirstOrDefaultAsync(v => v.UniqueCode == videoUniqueCode && v.UsuarioUniqueCode == usuarioUniqueCode, cancellationToken);
        }
    }
}
