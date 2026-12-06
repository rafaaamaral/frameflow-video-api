using FrameFlow.Video.Application.Common.Interfaces;
using FrameFlow.Video.Application.Events;
using FrameFlow.Video.Application.Exceptions;
using FrameFlow.Video.Application.Interfaces.Repositories;
using FrameFlow.Video.Application.Interfaces.Services;
using FrameFlow.Video.Application.Services.Videos.DTOs;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using VideoEntity = FrameFlow.Video.Domain.Aggregates.Videos.Video;

namespace FrameFlow.Video.Application.Services.Videos
{
    public class VideoService : IVideoService
    {
        private readonly IVideoRepository _videoRepository;
        private readonly IStorageService _storageService;
        private readonly IEventPublisher _eventPublisher;
        private readonly IUsuarioLogadoService _usuarioLogadoService;
        private readonly UploadVideoOptions _options;
        private readonly ILogger<VideoService> _logger;

        public VideoService(
            IVideoRepository videoRepository,
            IStorageService storageService,
            IEventPublisher eventPublisher,
            IUsuarioLogadoService usuarioLogadoService,
            IOptions<UploadVideoOptions> options,
            ILogger<VideoService> logger)
        {
            _videoRepository = videoRepository;
            _storageService = storageService;
            _eventPublisher = eventPublisher;
            _usuarioLogadoService = usuarioLogadoService;
            _options = options.Value;
            _logger = logger;
        }

        public async Task<VideoCriadoModel> EnviarAsync(ArquivoVideoModel arquivo, CancellationToken cancellationToken)
        {
            var usuarioUniqueCode = _usuarioLogadoService.UniqueCode;
            if (usuarioUniqueCode is null || usuarioUniqueCode == Guid.Empty)
                throw new UsuarioNaoAutenticadoException();

            var nomeSanitizado = NomeArquivoSanitizer.Sanitizar(arquivo?.NomeOriginal);
            var limite = _options.MaxFileSizeBytes > 0 ? _options.MaxFileSizeBytes : UploadVideoOptions.TamanhoMaximoPadraoBytes;
            var extensao = await ValidadorArquivoVideo.ValidarAsync(arquivo, nomeSanitizado, limite, cancellationToken);

            var videoUniqueCode = Guid.NewGuid();
            var storageKey = $"{usuarioUniqueCode:D}/{videoUniqueCode:D}{extensao}";
            var contentType = ValidadorArquivoVideo.NormalizarContentType(arquivo!.ContentType);

            var video = VideoEntity.Criar(
                videoUniqueCode,
                usuarioUniqueCode.Value,
                nomeSanitizado,
                contentType,
                arquivo.TamanhoBytes,
                storageKey);

            await _storageService.EnviarAsync(storageKey, arquivo.Conteudo, contentType, cancellationToken);

            try
            {
                await _videoRepository.AdicionarAsync(video, cancellationToken);
            }
            catch
            {
                await CompensarArmazenamentoAsync(storageKey);
                throw;
            }

            var evento = new ProcessamentoVideoSolicitado(
                Guid.NewGuid(),
                ProcessamentoVideoSolicitado.VersaoAtual,
                video.UniqueCode,
                usuarioUniqueCode.Value,
                storageKey,
                video.NomeOriginal,
                DateTime.UtcNow);

            try
            {
                await _eventPublisher.PublishAsync(evento, cancellationToken);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Falha ao publicar o evento {EventId} do vídeo {VideoUniqueCode}. Arquivo e registro foram preservados com status Pendente.", evento.EventId, evento.VideoUniqueCode);
                throw new PublicacaoEventoException("Falha ao publicar o evento de processamento do vídeo.", ex);
            }

            return new VideoCriadoModel(
                video.UniqueCode,
                video.NomeOriginal,
                video.ContentType,
                video.TamanhoBytes,
                video.Status.ToString(),
                video.DataCriacao);
        }

        public async Task<IReadOnlyList<VideoConsultaModel>> ListarAsync(CancellationToken cancellationToken)
        {
            var usuarioUniqueCode = _usuarioLogadoService.UniqueCode;
            if (usuarioUniqueCode is null || usuarioUniqueCode == Guid.Empty)
                throw new UsuarioNaoAutenticadoException();

            var videos = await _videoRepository.ListarPorUsuarioAsync(usuarioUniqueCode.Value, cancellationToken);
            return videos.Select(ParaConsultaModel).ToList();
        }

        public async Task<VideoConsultaModel> ObterAsync(Guid uniqueCode, CancellationToken cancellationToken)
        {
            if (uniqueCode == Guid.Empty)
                throw new ArquivoInvalidoException("O código único do vídeo é obrigatório.");

            var usuarioUniqueCode = _usuarioLogadoService.UniqueCode;
            if (usuarioUniqueCode is null || usuarioUniqueCode == Guid.Empty)
                throw new UsuarioNaoAutenticadoException();

            var video = await _videoRepository.ObterParaConsultaPorUniqueCodesAsync(uniqueCode, usuarioUniqueCode.Value, cancellationToken);
            if (video is null)
                throw new VideoNaoEncontradoException();

            return ParaConsultaModel(video);
        }

        public async Task<VideoDownloadModel> ObterDownloadZipAsync(Guid uniqueCode, CancellationToken cancellationToken)
        {
            if (uniqueCode == Guid.Empty)
                throw new ArquivoInvalidoException("O código único do vídeo é obrigatório.");

            var usuarioUniqueCode = _usuarioLogadoService.UniqueCode;
            if (usuarioUniqueCode is null || usuarioUniqueCode == Guid.Empty)
                throw new UsuarioNaoAutenticadoException();

            var video = await _videoRepository.ObterParaConsultaPorUniqueCodesAsync(uniqueCode, usuarioUniqueCode.Value, cancellationToken);
            if (video is null)
                throw new VideoNaoEncontradoException();

            if (video.Status != FrameFlow.Video.Domain.Aggregates.Videos.StatusVideo.Concluido || string.IsNullOrWhiteSpace(video.StorageKeyZip))
                throw new VideoNaoConcluidoException();

            var stream = await _storageService.ObterLeituraZipProcessadoAsync(video.StorageKeyZip, cancellationToken);
            return new VideoDownloadModel(stream, "application/zip", $"{video.UniqueCode:D}.zip");
        }

        private static VideoConsultaModel ParaConsultaModel(VideoEntity video)
        {
            return new VideoConsultaModel(
                video.UniqueCode,
                video.NomeOriginal,
                video.ContentType,
                video.TamanhoBytes,
                video.Status.ToString(),
                video.DataCriacao,
                video.DataAtualizacao,
                video.DataInicioProcessamento,
                video.DataFimProcessamento,
                video.TotalFrames,
                video.TamanhoZipBytes,
                video.CodigoErro,
                video.MensagemErro);
        }

        private async Task CompensarArmazenamentoAsync(string storageKey)
        {
            try
            {
                await _storageService.ExcluirAsync(storageKey, CancellationToken.None);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Falha ao excluir o objeto {StorageKey} durante a compensação após erro de persistência.", storageKey);
            }
        }
    }
}
