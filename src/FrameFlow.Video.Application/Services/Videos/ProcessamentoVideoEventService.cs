using FrameFlow.Video.Application.Events;
using FrameFlow.Video.Application.Interfaces.Repositories;
using FrameFlow.Video.Application.Interfaces.Services;
using FrameFlow.Video.Application.Services.Videos.DTOs;
using FrameFlow.Video.Domain.Aggregates.Videos;
using Microsoft.Extensions.Logging;
using VideoEntity = FrameFlow.Video.Domain.Aggregates.Videos.Video;

namespace FrameFlow.Video.Application.Services.Videos
{
    public class ProcessamentoVideoEventService : IProcessamentoVideoEventService
    {
        private readonly IVideoRepository _videoRepository;
        private readonly ILogger<ProcessamentoVideoEventService> _logger;

        public ProcessamentoVideoEventService(
            IVideoRepository videoRepository,
            ILogger<ProcessamentoVideoEventService> logger)
        {
            _videoRepository = videoRepository;
            _logger = logger;
        }

        public async Task<ResultadoTratamentoProcessamentoVideo> TratarAsync(ProcessamentoVideoIniciado evento, CancellationToken cancellationToken)
        {
            if (evento.EventVersion != ProcessamentoVideoIniciado.VersaoAtual)
                return ResultadoTratamentoProcessamentoVideo.VersaoInvalida;

            if (!IdentificadoresValidos(evento.VideoUniqueCode, evento.UsuarioUniqueCode) || evento.DataOcorrencia.Kind != DateTimeKind.Utc)
                return ResultadoTratamentoProcessamentoVideo.DadosInvalidos;

            var video = await _videoRepository.ObterPorUniqueCodesAsync(evento.VideoUniqueCode, evento.UsuarioUniqueCode, cancellationToken);
            if (video is null)
                return ResultadoTratamentoProcessamentoVideo.NaoEncontradoOuProprietarioDivergente;

            var resultadoTransicao = video.IniciarProcessamento(evento.DataOcorrencia);
            return await TratarResultadoTransicaoAsync(video, resultadoTransicao, cancellationToken);
        }

        public async Task<ResultadoTratamentoProcessamentoVideo> TratarAsync(ProcessamentoVideoConcluido evento, CancellationToken cancellationToken)
        {
            if (evento.EventVersion != ProcessamentoVideoConcluido.VersaoAtual)
                return ResultadoTratamentoProcessamentoVideo.VersaoInvalida;

            if (!IdentificadoresValidos(evento.VideoUniqueCode, evento.UsuarioUniqueCode)
                || evento.DataOcorrencia.Kind != DateTimeKind.Utc
                || string.IsNullOrWhiteSpace(evento.StorageKeyZip)
                || evento.TotalFrames <= 0
                || evento.TamanhoZipBytes <= 0)
            {
                return ResultadoTratamentoProcessamentoVideo.DadosInvalidos;
            }

            var video = await _videoRepository.ObterPorUniqueCodesAsync(evento.VideoUniqueCode, evento.UsuarioUniqueCode, cancellationToken);
            if (video is null)
                return ResultadoTratamentoProcessamentoVideo.NaoEncontradoOuProprietarioDivergente;

            var resultadoTransicao = video.ConcluirProcessamento(
                evento.StorageKeyZip,
                evento.TotalFrames,
                evento.TamanhoZipBytes,
                evento.DataOcorrencia);

            return await TratarResultadoTransicaoAsync(video, resultadoTransicao, cancellationToken);
        }

        public async Task<ResultadoTratamentoProcessamentoVideo> TratarAsync(ProcessamentoVideoFalhou evento, CancellationToken cancellationToken)
        {
            if (evento.EventVersion != ProcessamentoVideoFalhou.VersaoAtual)
                return ResultadoTratamentoProcessamentoVideo.VersaoInvalida;

            if (!IdentificadoresValidos(evento.VideoUniqueCode, evento.UsuarioUniqueCode)
                || evento.DataOcorrencia.Kind != DateTimeKind.Utc
                || string.IsNullOrWhiteSpace(evento.CodigoErro)
                || string.IsNullOrWhiteSpace(evento.MensagemErro))
            {
                return ResultadoTratamentoProcessamentoVideo.DadosInvalidos;
            }

            var video = await _videoRepository.ObterPorUniqueCodesAsync(evento.VideoUniqueCode, evento.UsuarioUniqueCode, cancellationToken);
            if (video is null)
                return ResultadoTratamentoProcessamentoVideo.NaoEncontradoOuProprietarioDivergente;

            var resultadoTransicao = video.FalharProcessamento(
                evento.CodigoErro,
                evento.MensagemErro,
                evento.DataOcorrencia);

            return await TratarResultadoTransicaoAsync(video, resultadoTransicao, cancellationToken);
        }

        private async Task<ResultadoTratamentoProcessamentoVideo> TratarResultadoTransicaoAsync(
            VideoEntity video,
            ResultadoTransicaoStatusVideo resultadoTransicao,
            CancellationToken cancellationToken)
        {
            if (resultadoTransicao == ResultadoTransicaoStatusVideo.Alterado)
            {
                await _videoRepository.AtualizarAsync(video, cancellationToken);
                return ResultadoTratamentoProcessamentoVideo.Alterado;
            }

            if (resultadoTransicao == ResultadoTransicaoStatusVideo.Ignorado)
                return ResultadoTratamentoProcessamentoVideo.Ignorado;

            _logger.LogWarning(
                "Conflito de transição no vídeo {VideoUniqueCode} do usuário {UsuarioUniqueCode}. Status atual: {Status}.",
                video.UniqueCode,
                video.UsuarioUniqueCode,
                video.Status);

            return ResultadoTratamentoProcessamentoVideo.Conflito;
        }

        private static bool IdentificadoresValidos(Guid videoUniqueCode, Guid usuarioUniqueCode)
        {
            return videoUniqueCode != Guid.Empty && usuarioUniqueCode != Guid.Empty;
        }
    }
}
