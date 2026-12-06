using FrameFlow.Video.Application.Events;
using FrameFlow.Video.Application.Services.Videos.DTOs;

namespace FrameFlow.Video.Application.Interfaces.Services
{
    public interface IProcessamentoVideoEventService
    {
        Task<ResultadoTratamentoProcessamentoVideo> TratarAsync(ProcessamentoVideoIniciado evento, CancellationToken cancellationToken);
        Task<ResultadoTratamentoProcessamentoVideo> TratarAsync(ProcessamentoVideoConcluido evento, CancellationToken cancellationToken);
        Task<ResultadoTratamentoProcessamentoVideo> TratarAsync(ProcessamentoVideoFalhou evento, CancellationToken cancellationToken);
    }
}
