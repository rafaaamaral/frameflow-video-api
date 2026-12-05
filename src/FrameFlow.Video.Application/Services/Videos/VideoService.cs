using FrameFlow.Video.Application.Common.Interfaces;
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
        private readonly IUsuarioLogadoService _usuarioLogadoService;
        private readonly UploadVideoOptions _options;
        private readonly ILogger<VideoService> _logger;

        public VideoService(
            IVideoRepository videoRepository,
            IStorageService storageService,
            IUsuarioLogadoService usuarioLogadoService,
            IOptions<UploadVideoOptions> options,
            ILogger<VideoService> logger)
        {
            _videoRepository = videoRepository;
            _storageService = storageService;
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

            return new VideoCriadoModel(
                video.UniqueCode,
                video.NomeOriginal,
                video.ContentType,
                video.TamanhoBytes,
                video.Status.ToString(),
                video.DataCriacao);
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
