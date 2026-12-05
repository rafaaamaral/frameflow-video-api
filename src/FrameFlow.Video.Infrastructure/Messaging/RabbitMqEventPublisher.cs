using FrameFlow.Video.Application.Exceptions;
using FrameFlow.Video.Application.Interfaces.Services;
using Microsoft.Extensions.Options;
using RabbitMQ.Client;
using System.Text.Json;

namespace FrameFlow.Video.Infrastructure.Messaging
{
    public sealed class RabbitMqEventPublisher : IEventPublisher, IAsyncDisposable
    {
        private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

        private readonly RabbitMqOptions _options;
        private readonly SemaphoreSlim _lock = new(1, 1);
        private IConnection? _connection;
        private IChannel? _channel;
        private bool _disposed;

        public RabbitMqEventPublisher(IOptions<RabbitMqOptions> options)
        {
            _options = options.Value;
        }

        public async Task PublishAsync<T>(T evento, CancellationToken cancellationToken = default) where T : class
        {
            ArgumentNullException.ThrowIfNull(evento);

            var timeout = TimeSpan.FromSeconds(_options.TimeoutSeconds > 0 ? _options.TimeoutSeconds : 10);
            using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeoutCts.CancelAfter(timeout);
            var token = timeoutCts.Token;

            var corpo = JsonSerializer.SerializeToUtf8Bytes(evento, evento.GetType(), JsonOptions);
            var propriedades = new BasicProperties
            {
                ContentType = "application/json",
                DeliveryMode = DeliveryModes.Persistent,
                MessageId = ObterEventId(evento)
            };

            try
            {
                // Um único canal compartilhado; a serialização do acesso garante segurança em uploads concorrentes.
                await _lock.WaitAsync(token);
                try
                {
                    var canal = await ObterCanalAsync(token);
                    await canal.BasicPublishAsync(
                        _options.Exchange,
                        _options.RoutingKey,
                        mandatory: true,
                        basicProperties: propriedades,
                        body: corpo,
                        cancellationToken: token);
                }
                finally
                {
                    _lock.Release();
                }
            }
            catch (Exception ex)
            {
                // Inclui mensagens não roteadas (basic.return) e confirmações negativas (nack).
                throw new PublicacaoEventoException("Falha ao publicar o evento no broker de mensageria.", ex);
            }
        }

        private static string? ObterEventId(object evento) =>
            evento.GetType().GetProperty("EventId")?.GetValue(evento)?.ToString();

        private async Task<IChannel> ObterCanalAsync(CancellationToken cancellationToken)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);

            if (_channel is { IsOpen: true })
                return _channel;

            if (_channel is not null)
            {
                await _channel.DisposeAsync();
                _channel = null;
            }

            if (_connection is not { IsOpen: true })
            {
                if (_connection is not null)
                {
                    await _connection.DisposeAsync();
                    _connection = null;
                }

                var factory = new ConnectionFactory
                {
                    HostName = _options.HostName,
                    Port = _options.Port,
                    VirtualHost = _options.VirtualHost,
                    UserName = _options.UserName ?? string.Empty,
                    Password = _options.Password ?? string.Empty,
                    AutomaticRecoveryEnabled = true,
                    TopologyRecoveryEnabled = true,
                    NetworkRecoveryInterval = TimeSpan.FromSeconds(5),
                    RequestedConnectionTimeout = TimeSpan.FromSeconds(_options.TimeoutSeconds > 0 ? _options.TimeoutSeconds : 10)
                };
                _connection = await factory.CreateConnectionAsync("frameflow-video-api", cancellationToken);
            }

            var canal = await _connection.CreateChannelAsync(
                new CreateChannelOptions(publisherConfirmationsEnabled: true, publisherConfirmationTrackingEnabled: true),
                cancellationToken);

            try
            {
                await canal.ExchangeDeclareAsync(_options.Exchange, ExchangeType.Topic, durable: true, autoDelete: false, cancellationToken: cancellationToken);
                await canal.QueueDeclareAsync(_options.Queue, durable: true, exclusive: false, autoDelete: false, cancellationToken: cancellationToken);
                await canal.QueueBindAsync(_options.Queue, _options.Exchange, _options.RoutingKey, cancellationToken: cancellationToken);
            }
            catch
            {
                await canal.DisposeAsync();
                throw;
            }

            _channel = canal;
            return canal;
        }

        public async ValueTask DisposeAsync()
        {
            if (_disposed)
                return;
            _disposed = true;

            if (_channel is not null)
            {
                try { await _channel.CloseAsync(); } catch { }
                await _channel.DisposeAsync();
            }

            if (_connection is not null)
            {
                try { await _connection.CloseAsync(); } catch { }
                await _connection.DisposeAsync();
            }

            _lock.Dispose();
        }
    }
}
