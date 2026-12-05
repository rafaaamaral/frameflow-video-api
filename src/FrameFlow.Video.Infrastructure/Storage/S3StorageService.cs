using Amazon.Runtime;
using Amazon.S3;
using Amazon.S3.Model;
using FrameFlow.Video.Application.Exceptions;
using FrameFlow.Video.Application.Interfaces.Services;
using Microsoft.Extensions.Options;

namespace FrameFlow.Video.Infrastructure.Storage
{
    public class S3StorageService : IStorageService
    {
        private readonly IAmazonS3 _s3;
        private readonly string _bucket;
        private readonly TimeSpan _timeout;

        public S3StorageService(IAmazonS3 s3, IOptions<StorageOptions> options)
        {
            var valor = options.Value;
            if (string.IsNullOrWhiteSpace(valor.OriginalBucket))
                throw new InvalidOperationException("A configuração Storage:OriginalBucket é obrigatória.");

            _s3 = s3;
            _bucket = valor.OriginalBucket;
            _timeout = TimeSpan.FromSeconds(valor.TimeoutSegundos);
        }

        public async Task EnviarAsync(string storageKey, Stream conteudo, string contentType, CancellationToken cancellationToken)
        {
            var request = new PutObjectRequest
            {
                BucketName = _bucket,
                Key = storageKey,
                InputStream = conteudo,
                ContentType = contentType,
                AutoCloseStream = false
            };

            try
            {
                await _s3.PutObjectAsync(request, cancellationToken);
            }
            catch (Exception ex) when (ex is AmazonServiceException or AmazonClientException or IOException or HttpRequestException)
            {
                throw new ArmazenamentoException("Falha ao armazenar o arquivo no object storage.", ex);
            }
        }

        public async Task ExcluirAsync(string storageKey, CancellationToken cancellationToken)
        {
            using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeoutCts.CancelAfter(_timeout);

            try
            {
                await _s3.DeleteObjectAsync(new DeleteObjectRequest { BucketName = _bucket, Key = storageKey }, timeoutCts.Token);
            }
            catch (Exception ex) when (ex is AmazonServiceException or AmazonClientException or IOException or HttpRequestException
                                       || (ex is OperationCanceledException && !cancellationToken.IsCancellationRequested))
            {
                throw new ArmazenamentoException("Falha ao excluir o arquivo do object storage.", ex);
            }
        }
    }
}
