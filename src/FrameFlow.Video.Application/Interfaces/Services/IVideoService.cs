using FrameFlow.Video.Application.Services.Videos.DTOs;

namespace FrameFlow.Video.Application.Interfaces.Services
{
    public interface IVideoService
    {
        Task<VideoCriadoModel> EnviarAsync(ArquivoVideoModel arquivo, CancellationToken cancellationToken);
    }
}
