using FrameFlow.Video.Application.Services.Videos.DTOs;

namespace FrameFlow.Video.Application.Interfaces.Services
{
    public interface IVideoService
    {
        Task<VideoCriadoModel> EnviarAsync(ArquivoVideoModel arquivo, CancellationToken cancellationToken);
        Task<IReadOnlyList<VideoConsultaModel>> ListarAsync(CancellationToken cancellationToken);
        Task<VideoConsultaModel> ObterAsync(Guid uniqueCode, CancellationToken cancellationToken);
        Task<VideoDownloadModel> ObterDownloadZipAsync(Guid uniqueCode, CancellationToken cancellationToken);
    }
}
