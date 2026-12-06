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
        private readonly string _bucketProcessado;
        private readonly TimeSpan _timeout;

        public S3StorageService(IAmazonS3 s3, IOptions<StorageOptions> options)
        {
            var valor = options.Value;
            if (string.IsNullOrWhiteSpace(valor.OriginalBucket))
                throw new InvalidOperationException("A configuração Storage:OriginalBucket é obrigatória.");

            if (string.IsNullOrWhiteSpace(valor.BucketProcessado))
                throw new InvalidOperationException("A configuração Storage:BucketProcessado é obrigatória.");

            _s3 = s3;
            _bucket = valor.OriginalBucket;
            _bucketProcessado = valor.BucketProcessado;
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

        public async Task<Stream> ObterLeituraZipProcessadoAsync(string storageKeyZip, CancellationToken cancellationToken)
        {
            using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeoutCts.CancelAfter(_timeout);

            try
            {
                var response = await _s3.GetObjectAsync(new GetObjectRequest
                {
                    BucketName = _bucketProcessado,
                    Key = storageKeyZip
                }, timeoutCts.Token);

                return new StreamRespostaS3(response);
            }
            catch (Exception ex) when (ex is AmazonServiceException or AmazonClientException or IOException or HttpRequestException
                                       || (ex is OperationCanceledException && !cancellationToken.IsCancellationRequested))
            {
                throw new ArmazenamentoException("Falha ao obter o arquivo do object storage.", ex);
            }
        }

        private sealed class StreamRespostaS3 : Stream
        {
            private readonly GetObjectResponse _response;
            private readonly Stream _inner;

            public StreamRespostaS3(GetObjectResponse response)
            {
                _response = response;
                _inner = response.ResponseStream;
            }

            public override bool CanRead => _inner.CanRead;
            public override bool CanSeek => _inner.CanSeek;
            public override bool CanWrite => _inner.CanWrite;
            public override long Length => _inner.Length;
            public override long Position
            {
                get => _inner.Position;
                set => _inner.Position = value;
            }

            public override void Flush() => _inner.Flush();
            public override int Read(byte[] buffer, int offset, int count) => _inner.Read(buffer, offset, count);
            public override long Seek(long offset, SeekOrigin origin) => _inner.Seek(offset, origin);
            public override void SetLength(long value) => _inner.SetLength(value);
            public override void Write(byte[] buffer, int offset, int count) => _inner.Write(buffer, offset, count);
            public override Task FlushAsync(CancellationToken cancellationToken) => _inner.FlushAsync(cancellationToken);
            public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) => _inner.ReadAsync(buffer, offset, count, cancellationToken);
            public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default) => _inner.ReadAsync(buffer, cancellationToken);
            public override Task WriteAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) => _inner.WriteAsync(buffer, offset, count, cancellationToken);
            public override ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default) => _inner.WriteAsync(buffer, cancellationToken);

            protected override void Dispose(bool disposing)
            {
                if (disposing)
                {
                    _inner.Dispose();
                    _response.Dispose();
                }

                base.Dispose(disposing);
            }

            public override async ValueTask DisposeAsync()
            {
                await _inner.DisposeAsync();
                _response.Dispose();
                await base.DisposeAsync();
            }
        }
    }
}
