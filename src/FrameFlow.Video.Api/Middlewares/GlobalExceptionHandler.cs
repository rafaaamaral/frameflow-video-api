using Amazon.Runtime;
using FrameFlow.Video.Application.Exceptions;
using FrameFlow.Video.Domain.Exceptions;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using System.Net;
using IExceptionHandler = Microsoft.AspNetCore.Diagnostics.IExceptionHandler;

namespace FrameFlow.Video.Api.Middlewares
{
    public class GlobalExceptionHandler : IExceptionHandler
    {
        private readonly ILogger<GlobalExceptionHandler> _logger;

        public GlobalExceptionHandler(ILogger<GlobalExceptionHandler> logger)
        {
            _logger = logger;
        }

        public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
        {
            if (exception is OperationCanceledException && httpContext.RequestAborted.IsCancellationRequested)
            {
                httpContext.Response.StatusCode = 499;
                return true;
            }

            var (statusCode, title, detail) = exception switch
            {
                ArquivoInvalidoException or DomainException =>
                    (StatusCodes.Status400BadRequest, "Dados inválidos", exception.Message),
                UsuarioNaoAutenticadoException =>
                    (StatusCodes.Status401Unauthorized, "Não autorizado", exception.Message),
                VideoNaoEncontradoException =>
                    (StatusCodes.Status404NotFound, "Não encontrado", exception.Message),
                VideoNaoConcluidoException =>
                    (StatusCodes.Status409Conflict, "Conflito", exception.Message),
                ArquivoExcedeLimiteException =>
                    (StatusCodes.Status413PayloadTooLarge, "Arquivo muito grande", exception.Message),
                FormatoNaoSuportadoException =>
                    (StatusCodes.Status415UnsupportedMediaType, "Formato não suportado", exception.Message),
                BadHttpRequestException { StatusCode: StatusCodes.Status413PayloadTooLarge } =>
                    (StatusCodes.Status413PayloadTooLarge, "Arquivo muito grande", "O tamanho da requisição excede o limite permitido."),
                InvalidDataException e when e.Message.Contains("length limit", StringComparison.OrdinalIgnoreCase) =>
                    (StatusCodes.Status413PayloadTooLarge, "Arquivo muito grande", "O tamanho da requisição excede o limite permitido."),
                InvalidDataException or BadHttpRequestException =>
                    (StatusCodes.Status400BadRequest, "Dados inválidos", "A requisição é inválida."),
                PublicacaoEventoException =>
                    (StatusCodes.Status503ServiceUnavailable, "Serviço indisponível", "O upload foi recebido, mas o processamento não pôde ser solicitado no momento. Tente novamente mais tarde."),
                ArmazenamentoException e when IndisponibilidadeArmazenamento(e) =>
                    (StatusCodes.Status503ServiceUnavailable, "Serviço indisponível", "O armazenamento de arquivos está temporariamente indisponível."),
                _ =>
                    (StatusCodes.Status500InternalServerError, "Erro interno", "Ocorreu um erro inesperado ao processar a requisição.")
            };

            if (statusCode >= StatusCodes.Status500InternalServerError)
                _logger.LogError(exception, "Falha ao processar a requisição {Method} {Path}.", httpContext.Request.Method, httpContext.Request.Path);

            httpContext.Response.StatusCode = statusCode;

            await httpContext.Response.WriteAsJsonAsync(new ProblemDetails
            {
                Status = statusCode,
                Title = title,
                Detail = detail
            }, cancellationToken);

            return true;
        }

        private static bool IndisponibilidadeArmazenamento(ArmazenamentoException exception) =>
            exception.InnerException switch
            {
                AmazonServiceException s => (int)s.StatusCode >= 500 || s.StatusCode == HttpStatusCode.TooManyRequests,
                AmazonClientException or HttpRequestException or IOException or OperationCanceledException => true,
                _ => false
            };
    }
}
