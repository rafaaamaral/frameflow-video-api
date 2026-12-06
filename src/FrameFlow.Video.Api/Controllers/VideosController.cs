using FrameFlow.Video.Application.Exceptions;
using FrameFlow.Video.Application.Interfaces.Services;
using FrameFlow.Video.Application.Services.Videos.DTOs;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FrameFlow.Video.Api.Controllers
{
    [ApiController]
    [Authorize]
    [Route("api/videos")]
    public class VideosController : ControllerBase
    {
        private readonly IVideoService _videoService;

        public VideosController(IVideoService videoService)
        {
            _videoService = videoService;
        }

        [HttpGet]
        [Produces("application/json")]
        [ProducesResponseType(typeof(IReadOnlyList<VideoConsultaModel>), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status500InternalServerError)]
        public async Task<IActionResult> Listar(CancellationToken cancellationToken)
        {
            var resultado = await _videoService.ListarAsync(cancellationToken);
            return Ok(resultado);
        }

        [HttpGet("{uniqueCode:guid}")]
        [Produces("application/json")]
        [ProducesResponseType(typeof(VideoConsultaModel), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status500InternalServerError)]
        public async Task<IActionResult> Obter(Guid uniqueCode, CancellationToken cancellationToken)
        {
            var resultado = await _videoService.ObterAsync(uniqueCode, cancellationToken);
            return Ok(resultado);
        }

        [HttpGet("{uniqueCode:guid}/download")]
        [Produces("application/zip")]
        [ProducesResponseType(typeof(FileStreamResult), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
        [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status500InternalServerError)]
        [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
        public async Task<IActionResult> Download(Guid uniqueCode, CancellationToken cancellationToken)
        {
            var resultado = await _videoService.ObterDownloadZipAsync(uniqueCode, cancellationToken);
            HttpContext.Response.RegisterForDispose(resultado.Conteudo);
            return File(resultado.Conteudo, resultado.ContentType, resultado.NomeArquivo);
        }

        /// <summary>Envia um vídeo (MP4, MOV, AVI ou MKV) para processamento.</summary>
        /// <param name="file">Arquivo de vídeo (campo multipart "file").</param>
        /// <param name="cancellationToken"></param>
        [HttpPost]
        [Consumes("multipart/form-data")]
        [Produces("application/json")]
        [ProducesResponseType(typeof(VideoCriadoModel), StatusCodes.Status201Created)]
        [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status413PayloadTooLarge)]
        [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status415UnsupportedMediaType)]
        [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status500InternalServerError)]
        [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
        public async Task<IActionResult> Enviar(IFormFile file, CancellationToken cancellationToken)
        {
            if (file is null)
                throw new ArquivoInvalidoException("O arquivo é obrigatório.");

            await using var stream = file.OpenReadStream();

            var resultado = await _videoService.EnviarAsync(
                new ArquivoVideoModel(stream, file.FileName, file.ContentType, file.Length),
                cancellationToken);

            return StatusCode(StatusCodes.Status201Created, resultado);
        }
    }
}
