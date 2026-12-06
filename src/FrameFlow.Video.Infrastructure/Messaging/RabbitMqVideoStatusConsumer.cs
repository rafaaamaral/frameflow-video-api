using FrameFlow.Video.Application.Events;
using FrameFlow.Video.Application.Interfaces.Services;
using FrameFlow.Video.Application.Services.Videos.DTOs;
using FrameFlow.Video.Domain.Exceptions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;
using RabbitMQ.Client.Exceptions;
using System.Text.Json;

namespace FrameFlow.Video.Infrastructure.Messaging
{
    public sealed class RabbitMqVideoStatusConsumer : BackgroundService
    {
        private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

        private const string ExchangeNamePadrao = "frameflow.events";
        private const string RoutingKeyIniciado = "video.processamento.iniciado";
        private const string RoutingKeyConcluido = "video.processamento.concluido";
        private const string RoutingKeyFalhou = "video.processamento.falhou";

        private readonly IServiceScopeFactory _scopeFactory;
        private readonly ILogger<RabbitMqVideoStatusConsumer> _logger;
        private readonly RabbitMqOptions _rabbitMqOptions;
        private readonly RabbitMqStatusConsumerOptions _statusOptions;

        private IConnection? _connection;
        private IChannel? _channel;
        private string? _consumerTag;

        public RabbitMqVideoStatusConsumer(
            IServiceScopeFactory scopeFactory,
            IOptions<RabbitMqOptions> rabbitMqOptions,
            IOptions<RabbitMqStatusConsumerOptions> statusOptions,
            ILogger<RabbitMqVideoStatusConsumer> logger)
        {
            _scopeFactory = scopeFactory;
            _logger = logger;
            _rabbitMqOptions = rabbitMqOptions.Value;
            _statusOptions = statusOptions.Value;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            if (!_statusOptions.Enabled)
            {
                _logger.LogInformation("RabbitMQ status consumer desabilitado por configuração.");
                return;
            }

            var retryInterval = TimeSpan.FromSeconds(_statusOptions.RetryIntervalSeconds > 0 ? _statusOptions.RetryIntervalSeconds : 5);

            while (!stoppingToken.IsCancellationRequested)
            {
                try
                {
                    await InicializarConsumoAsync(stoppingToken);
                    _logger.LogInformation("RabbitMQ status consumer conectado. Exchange={Exchange} Queue={Queue}", ObterExchange(), ObterQueue());

                    while (!stoppingToken.IsCancellationRequested)
                    {
                        if (_connection is not { IsOpen: true } || _channel is not { IsOpen: true })
                            throw new InvalidOperationException("Conexão/canal do status consumer não está disponível.");

                        await Task.Delay(TimeSpan.FromSeconds(1), stoppingToken);
                    }
                }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                {
                    break;
                }
                catch (BrokerUnreachableException ex)
                {
                    _logger.LogWarning(ex, "Não foi possível conectar ao RabbitMQ status consumer. Nova tentativa em {RetryIntervalSeconds}s.", retryInterval.TotalSeconds);
                    await EsperarRetryAsync(retryInterval, stoppingToken);
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Falha inesperada no RabbitMQ status consumer. Nova tentativa em {RetryIntervalSeconds}s.", retryInterval.TotalSeconds);
                    await EsperarRetryAsync(retryInterval, stoppingToken);
                }
                finally
                {
                    await LiberarRecursosAsync();
                }
            }
        }

        public override async Task StopAsync(CancellationToken cancellationToken)
        {
            await base.StopAsync(cancellationToken);
            await LiberarRecursosAsync();
        }

        private async Task InicializarConsumoAsync(CancellationToken cancellationToken)
        {
            var factory = new ConnectionFactory
            {
                HostName = _rabbitMqOptions.HostName,
                Port = _rabbitMqOptions.Port,
                VirtualHost = _rabbitMqOptions.VirtualHost,
                UserName = _rabbitMqOptions.UserName ?? string.Empty,
                Password = _rabbitMqOptions.Password ?? string.Empty,
                AutomaticRecoveryEnabled = true,
                TopologyRecoveryEnabled = true,
                NetworkRecoveryInterval = TimeSpan.FromSeconds(_statusOptions.RetryIntervalSeconds > 0 ? _statusOptions.RetryIntervalSeconds : 5),
                ConsumerDispatchConcurrency = 1,
                RequestedConnectionTimeout = TimeSpan.FromSeconds(_rabbitMqOptions.TimeoutSeconds > 0 ? _rabbitMqOptions.TimeoutSeconds : 10)
            };

            _connection = await factory.CreateConnectionAsync("frameflow-video-api-status-consumer", cancellationToken);

            _channel = await _connection.CreateChannelAsync(cancellationToken: cancellationToken);

            await _channel.ExchangeDeclareAsync(ObterExchange(), ExchangeType.Topic, durable: true, autoDelete: false, cancellationToken: cancellationToken);
            await _channel.QueueDeclareAsync(ObterQueue(), durable: true, exclusive: false, autoDelete: false, cancellationToken: cancellationToken);
            await _channel.QueueBindAsync(ObterQueue(), ObterExchange(), RoutingKeyIniciado, cancellationToken: cancellationToken);
            await _channel.QueueBindAsync(ObterQueue(), ObterExchange(), RoutingKeyConcluido, cancellationToken: cancellationToken);
            await _channel.QueueBindAsync(ObterQueue(), ObterExchange(), RoutingKeyFalhou, cancellationToken: cancellationToken);
            await _channel.BasicQosAsync(prefetchSize: 0, prefetchCount: ObterPrefetchCount(), global: false, cancellationToken: cancellationToken);

            var consumer = new AsyncEventingBasicConsumer(_channel);
            consumer.ReceivedAsync += async (_, ea) => await TratarEntregaAsync(ea, cancellationToken);
            _consumerTag = await _channel.BasicConsumeAsync(ObterQueue(), autoAck: false, consumer: consumer, cancellationToken: cancellationToken);
        }

        private async Task TratarEntregaAsync(BasicDeliverEventArgs entrega, CancellationToken stoppingToken)
        {
            if (stoppingToken.IsCancellationRequested)
                return;

            var canal = _channel;
            if (canal is null)
                return;

            try
            {
                var resultado = await ProcessarMensagemAsync(entrega, stoppingToken);

                if (stoppingToken.IsCancellationRequested)
                    return;

                switch (resultado)
                {
                    case ResultadoConfirmacaoMensagem.Ack:
                        await canal.BasicAckAsync(entrega.DeliveryTag, multiple: false, cancellationToken: stoppingToken);
                        break;

                    case ResultadoConfirmacaoMensagem.NackSemRequeue:
                        await canal.BasicNackAsync(entrega.DeliveryTag, multiple: false, requeue: false, cancellationToken: stoppingToken);
                        break;

                    case ResultadoConfirmacaoMensagem.NackComRequeue:
                        await canal.BasicNackAsync(entrega.DeliveryTag, multiple: false, requeue: true, cancellationToken: stoppingToken);
                        _logger.LogWarning("Mensagem reenfileirada após falha inesperada. Sem Inbox/DLQ, pode haver requeue contínuo. RoutingKey={RoutingKey}", entrega.RoutingKey);
                        break;

                    case ResultadoConfirmacaoMensagem.SemAcao:
                        break;
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                // Sem ACK/NACK no encerramento do host.
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Falha ao confirmar mensagem de status. DeliveryTag={DeliveryTag} RoutingKey={RoutingKey}", entrega.DeliveryTag, entrega.RoutingKey);
                if (!stoppingToken.IsCancellationRequested)
                    await canal.BasicNackAsync(entrega.DeliveryTag, multiple: false, requeue: true, cancellationToken: stoppingToken);
            }
        }

        private async Task<ResultadoConfirmacaoMensagem> ProcessarMensagemAsync(BasicDeliverEventArgs entrega, CancellationToken cancellationToken)
        {
            await using var escopo = _scopeFactory.CreateAsyncScope();
            var service = escopo.ServiceProvider.GetRequiredService<IProcessamentoVideoEventService>();

            try
            {
                return entrega.RoutingKey switch
                {
                    RoutingKeyIniciado => await ProcessarIniciadoAsync(entrega.Body, service, cancellationToken),
                    RoutingKeyConcluido => await ProcessarConcluidoAsync(entrega.Body, service, cancellationToken),
                    RoutingKeyFalhou => await ProcessarFalhouAsync(entrega.Body, service, cancellationToken),
                    _ => TratarRoutingKeyDesconhecida(entrega.RoutingKey)
                };
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                return ResultadoConfirmacaoMensagem.SemAcao;
            }
            catch (DomainException ex)
            {
                _logger.LogWarning(ex, "Mensagem de status rejeitada por validação de domínio. RoutingKey={RoutingKey}", entrega.RoutingKey);
                return ResultadoConfirmacaoMensagem.NackSemRequeue;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Falha inesperada no processamento da mensagem de status. RoutingKey={RoutingKey}", entrega.RoutingKey);
                return ResultadoConfirmacaoMensagem.NackComRequeue;
            }
        }

        private async Task<ResultadoConfirmacaoMensagem> ProcessarIniciadoAsync(
            ReadOnlyMemory<byte> corpo,
            IProcessamentoVideoEventService service,
            CancellationToken cancellationToken)
        {
            var evento = Desserializar<ProcessamentoVideoIniciado>(corpo);
            if (evento is null)
                return ResultadoConfirmacaoMensagem.NackSemRequeue;

            var resultado = await service.TratarAsync(evento, cancellationToken);
            return MapearResultadoTratamento(resultado, "video.processamento.iniciado", evento.EventId, evento.VideoUniqueCode);
        }

        private async Task<ResultadoConfirmacaoMensagem> ProcessarConcluidoAsync(
            ReadOnlyMemory<byte> corpo,
            IProcessamentoVideoEventService service,
            CancellationToken cancellationToken)
        {
            var evento = Desserializar<ProcessamentoVideoConcluido>(corpo);
            if (evento is null)
                return ResultadoConfirmacaoMensagem.NackSemRequeue;

            var resultado = await service.TratarAsync(evento, cancellationToken);
            return MapearResultadoTratamento(resultado, "video.processamento.concluido", evento.EventId, evento.VideoUniqueCode);
        }

        private async Task<ResultadoConfirmacaoMensagem> ProcessarFalhouAsync(
            ReadOnlyMemory<byte> corpo,
            IProcessamentoVideoEventService service,
            CancellationToken cancellationToken)
        {
            var evento = Desserializar<ProcessamentoVideoFalhou>(corpo);
            if (evento is null)
                return ResultadoConfirmacaoMensagem.NackSemRequeue;

            var resultado = await service.TratarAsync(evento, cancellationToken);
            return MapearResultadoTratamento(resultado, "video.processamento.falhou", evento.EventId, evento.VideoUniqueCode);
        }

        private ResultadoConfirmacaoMensagem MapearResultadoTratamento(
            ResultadoTratamentoProcessamentoVideo resultado,
            string routingKey,
            Guid eventId,
            Guid videoUniqueCode)
        {
            switch (resultado)
            {
                case ResultadoTratamentoProcessamentoVideo.Alterado:
                    return ResultadoConfirmacaoMensagem.Ack;

                case ResultadoTratamentoProcessamentoVideo.Ignorado:
                    return ResultadoConfirmacaoMensagem.Ack;

                case ResultadoTratamentoProcessamentoVideo.Conflito:
                    _logger.LogWarning("Conflito no tratamento de evento de status. RoutingKey={RoutingKey} EventId={EventId} VideoUniqueCode={VideoUniqueCode}", routingKey, eventId, videoUniqueCode);
                    return ResultadoConfirmacaoMensagem.Ack;

                case ResultadoTratamentoProcessamentoVideo.NaoEncontradoOuProprietarioDivergente:
                    _logger.LogWarning("Mensagem rejeitada por vídeo inexistente ou proprietário divergente. RoutingKey={RoutingKey} EventId={EventId} VideoUniqueCode={VideoUniqueCode}", routingKey, eventId, videoUniqueCode);
                    return ResultadoConfirmacaoMensagem.NackSemRequeue;

                case ResultadoTratamentoProcessamentoVideo.VersaoInvalida:
                    _logger.LogWarning("Mensagem rejeitada por versão não suportada. RoutingKey={RoutingKey} EventId={EventId}", routingKey, eventId);
                    return ResultadoConfirmacaoMensagem.NackSemRequeue;

                case ResultadoTratamentoProcessamentoVideo.DadosInvalidos:
                    _logger.LogWarning("Mensagem rejeitada por dados inválidos. RoutingKey={RoutingKey} EventId={EventId}", routingKey, eventId);
                    return ResultadoConfirmacaoMensagem.NackSemRequeue;

                default:
                    _logger.LogWarning("Resultado de tratamento desconhecido ({Resultado}). RoutingKey={RoutingKey} EventId={EventId}", resultado, routingKey, eventId);
                    return ResultadoConfirmacaoMensagem.NackComRequeue;
            }
        }

        private ResultadoConfirmacaoMensagem TratarRoutingKeyDesconhecida(string routingKey)
        {
            _logger.LogWarning("Mensagem rejeitada: routing key desconhecida. RoutingKey={RoutingKey}", routingKey);
            return ResultadoConfirmacaoMensagem.NackSemRequeue;
        }

        private TEvento? Desserializar<TEvento>(ReadOnlyMemory<byte> corpo) where TEvento : class
        {
            try
            {
                var evento = JsonSerializer.Deserialize<TEvento>(corpo.Span, JsonOptions);
                if (evento is null)
                    _logger.LogWarning("Mensagem rejeitada: corpo JSON vazio ou nulo para {TipoEvento}.", typeof(TEvento).Name);
                return evento;
            }
            catch (JsonException ex)
            {
                _logger.LogWarning(ex, "Mensagem rejeitada: JSON inválido para {TipoEvento}.", typeof(TEvento).Name);
                return null;
            }
        }

        private ushort ObterPrefetchCount()
        {
            if (_statusOptions.PrefetchCount > 0)
                return _statusOptions.PrefetchCount;

            return 1;
        }

        private string ObterExchange()
        {
            return string.IsNullOrWhiteSpace(_rabbitMqOptions.Exchange) ? ExchangeNamePadrao : _rabbitMqOptions.Exchange;
        }

        private string ObterQueue()
        {
            return string.IsNullOrWhiteSpace(_statusOptions.Queue) ? "frameflow.video.status" : _statusOptions.Queue;
        }

        private static async Task EsperarRetryAsync(TimeSpan retryInterval, CancellationToken cancellationToken)
        {
            await Task.Delay(retryInterval, cancellationToken);
        }

        private async Task LiberarRecursosAsync()
        {
            var consumerTag = _consumerTag;
            var channel = _channel;
            var connection = _connection;

            _consumerTag = null;
            _channel = null;
            _connection = null;

            if (channel is not null)
            {
                try
                {
                    if (!string.IsNullOrWhiteSpace(consumerTag) && channel.IsOpen)
                        await channel.BasicCancelAsync(consumerTag);
                }
                catch { }

                try
                {
                    if (channel.IsOpen)
                        await channel.CloseAsync();
                }
                catch { }

                try
                {
                    await channel.DisposeAsync();
                }
                catch { }
            }

            if (connection is not null)
            {
                try
                {
                    if (connection.IsOpen)
                        await connection.CloseAsync();
                }
                catch { }

                try
                {
                    await connection.DisposeAsync();
                }
                catch { }
            }

        }

        private enum ResultadoConfirmacaoMensagem
        {
            Ack,
            NackSemRequeue,
            NackComRequeue,
            SemAcao
        }
    }
}
