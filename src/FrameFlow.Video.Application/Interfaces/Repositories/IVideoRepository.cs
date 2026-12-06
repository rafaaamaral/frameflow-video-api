using VideoEntity = FrameFlow.Video.Domain.Aggregates.Videos.Video;

namespace FrameFlow.Video.Application.Interfaces.Repositories
{
    public interface IVideoRepository
    {
        Task AdicionarAsync(VideoEntity video, CancellationToken cancellationToken);
        Task<VideoEntity?> ObterPorUniqueCodesAsync(Guid videoUniqueCode, Guid usuarioUniqueCode, CancellationToken cancellationToken);
        Task AtualizarAsync(VideoEntity video, CancellationToken cancellationToken);
        Task<IReadOnlyList<VideoEntity>> ListarPorUsuarioAsync(Guid usuarioUniqueCode, CancellationToken cancellationToken);
        Task<VideoEntity?> ObterParaConsultaPorUniqueCodesAsync(Guid videoUniqueCode, Guid usuarioUniqueCode, CancellationToken cancellationToken);
    }
}
