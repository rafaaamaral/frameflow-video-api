using FrameFlow.Video.Application.Events;
using FrameFlow.Video.Application.Interfaces.Services;
using FrameFlow.Video.Application.Services.Videos.DTOs;
using FrameFlow.Video.Infrastructure.Messaging;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Moq;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;
using System.Reflection;
using System.Text;
using System.Text.Json;

namespace FrameFlow.Video.UnitTests.Infrastructure
{
    public class RabbitMqVideoStatusConsumerTests
    {
        private readonly JsonSerializerOptions _jsonOptions = new(JsonSerializerDefaults.Web);

        [Fact]
        public async Task Desserializa_EventoIniciado()
        {
            ProcessamentoVideoIniciado? recebido = null;
            var service = new Mock<IProcessamentoVideoEventService>();
            service.Setup(s => s.TratarAsync(It.IsAny<ProcessamentoVideoIniciado>(), It.IsAny<CancellationToken>()))
                .Callback<ProcessamentoVideoIniciado, CancellationToken>((e, _) => recebido = e)
                .ReturnsAsync(ResultadoTratamentoProcessamentoVideo.Alterado);

            var channel = CriarCanal();
            var sut = CriarConsumer(service.Object, channel.Object);
            var payload = JsonSerializer.SerializeToUtf8Bytes(new ProcessamentoVideoIniciado(Guid.NewGuid(), 1, Guid.NewGuid(), Guid.NewGuid(), DateTime.UtcNow), _jsonOptions);

            await InvocarTratarEntregaAsync(sut, CriarEntrega("video.processamento.iniciado", payload, 10), CancellationToken.None);

            Assert.NotNull(recebido);
            channel.Verify(c => c.BasicAckAsync(10, false, It.IsAny<CancellationToken>()), Times.Once);
        }

        [Fact]
        public async Task Desserializa_EventoConcluido_CompativelComJsonWorker()
        {
            ProcessamentoVideoConcluido? recebido = null;
            var service = new Mock<IProcessamentoVideoEventService>();
            service.Setup(s => s.TratarAsync(It.IsAny<ProcessamentoVideoConcluido>(), It.IsAny<CancellationToken>()))
                .Callback<ProcessamentoVideoConcluido, CancellationToken>((e, _) => recebido = e)
                .ReturnsAsync(ResultadoTratamentoProcessamentoVideo.Alterado);

            var eventId = Guid.NewGuid();
            var videoUniqueCode = Guid.NewGuid();
            var usuarioUniqueCode = Guid.NewGuid();
            var jsonWorker = $"{{\"eventId\":\"{eventId}\",\"eventVersion\":1,\"videoUniqueCode\":\"{videoUniqueCode}\",\"usuarioUniqueCode\":\"{usuarioUniqueCode}\",\"dataOcorrencia\":\"2026-01-10T10:00:00Z\",\"storageKeyZip\":\"{usuarioUniqueCode:D}/{videoUniqueCode:D}.zip\",\"totalFrames\":7,\"tamanhoZipBytes\":555}}";

            var channel = CriarCanal();
            var sut = CriarConsumer(service.Object, channel.Object);

            await InvocarTratarEntregaAsync(sut, CriarEntrega("video.processamento.concluido", Encoding.UTF8.GetBytes(jsonWorker), 11), CancellationToken.None);

            Assert.NotNull(recebido);
            Assert.Equal(eventId, recebido!.EventId);
            Assert.Equal(1, recebido.EventVersion);
            Assert.Equal(videoUniqueCode, recebido.VideoUniqueCode);
            Assert.Equal(usuarioUniqueCode, recebido.UsuarioUniqueCode);
            Assert.Equal(7, recebido.TotalFrames);
            Assert.Equal(555, recebido.TamanhoZipBytes);
            channel.Verify(c => c.BasicAckAsync(11, false, It.IsAny<CancellationToken>()), Times.Once);
        }

        [Fact]
        public async Task Desserializa_EventoFalhou()
        {
            ProcessamentoVideoFalhou? recebido = null;
            var service = new Mock<IProcessamentoVideoEventService>();
            service.Setup(s => s.TratarAsync(It.IsAny<ProcessamentoVideoFalhou>(), It.IsAny<CancellationToken>()))
                .Callback<ProcessamentoVideoFalhou, CancellationToken>((e, _) => recebido = e)
                .ReturnsAsync(ResultadoTratamentoProcessamentoVideo.Alterado);

            var channel = CriarCanal();
            var sut = CriarConsumer(service.Object, channel.Object);
            var payload = JsonSerializer.SerializeToUtf8Bytes(new ProcessamentoVideoFalhou(Guid.NewGuid(), 1, Guid.NewGuid(), Guid.NewGuid(), DateTime.UtcNow, "COD", "msg"), _jsonOptions);

            await InvocarTratarEntregaAsync(sut, CriarEntrega("video.processamento.falhou", payload, 12), CancellationToken.None);

            Assert.NotNull(recebido);
            channel.Verify(c => c.BasicAckAsync(12, false, It.IsAny<CancellationToken>()), Times.Once);
        }

        [Fact]
        public async Task RoutingKeyDesconhecida_NackSemRequeue()
        {
            var service = new Mock<IProcessamentoVideoEventService>();
            var channel = CriarCanal();
            var sut = CriarConsumer(service.Object, channel.Object);
            var payload = Encoding.UTF8.GetBytes("{}");

            await InvocarTratarEntregaAsync(sut, CriarEntrega("video.processamento.desconhecido", payload, 13), CancellationToken.None);

            channel.Verify(c => c.BasicNackAsync(13, false, false, It.IsAny<CancellationToken>()), Times.Once);
            service.Verify(s => s.TratarAsync(It.IsAny<ProcessamentoVideoIniciado>(), It.IsAny<CancellationToken>()), Times.Never);
            service.Verify(s => s.TratarAsync(It.IsAny<ProcessamentoVideoConcluido>(), It.IsAny<CancellationToken>()), Times.Never);
            service.Verify(s => s.TratarAsync(It.IsAny<ProcessamentoVideoFalhou>(), It.IsAny<CancellationToken>()), Times.Never);
        }

        [Fact]
        public async Task JsonInvalido_NackSemRequeue()
        {
            var service = new Mock<IProcessamentoVideoEventService>();
            var channel = CriarCanal();
            var sut = CriarConsumer(service.Object, channel.Object);

            await InvocarTratarEntregaAsync(sut, CriarEntrega("video.processamento.iniciado", Encoding.UTF8.GetBytes("{invalido"), 14), CancellationToken.None);

            channel.Verify(c => c.BasicNackAsync(14, false, false, It.IsAny<CancellationToken>()), Times.Once);
        }

        [Theory]
        [InlineData(ResultadoTratamentoProcessamentoVideo.Alterado)]
        [InlineData(ResultadoTratamentoProcessamentoVideo.Ignorado)]
        [InlineData(ResultadoTratamentoProcessamentoVideo.Conflito)]
        public async Task Ack_Para_Alterado_Ignorado_Conflito(ResultadoTratamentoProcessamentoVideo resultado)
        {
            var service = new Mock<IProcessamentoVideoEventService>();
            service.Setup(s => s.TratarAsync(It.IsAny<ProcessamentoVideoIniciado>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync(resultado);

            var channel = CriarCanal();
            var sut = CriarConsumer(service.Object, channel.Object);
            var payload = JsonSerializer.SerializeToUtf8Bytes(new ProcessamentoVideoIniciado(Guid.NewGuid(), 1, Guid.NewGuid(), Guid.NewGuid(), DateTime.UtcNow), _jsonOptions);

            await InvocarTratarEntregaAsync(sut, CriarEntrega("video.processamento.iniciado", payload, 15), CancellationToken.None);

            channel.Verify(c => c.BasicAckAsync(15, false, It.IsAny<CancellationToken>()), Times.Once);
            channel.Verify(c => c.BasicNackAsync(It.IsAny<ulong>(), It.IsAny<bool>(), It.IsAny<bool>(), It.IsAny<CancellationToken>()), Times.Never);
        }

        [Fact]
        public async Task Ack_SomenteApos_ProcessamentoConcluido()
        {
            var tcs = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            var service = new Mock<IProcessamentoVideoEventService>();
            service.Setup(s => s.TratarAsync(It.IsAny<ProcessamentoVideoIniciado>(), It.IsAny<CancellationToken>()))
                .Returns<ProcessamentoVideoIniciado, CancellationToken>(async (_, _) =>
                {
                    await tcs.Task;
                    return ResultadoTratamentoProcessamentoVideo.Alterado;
                });

            var channel = CriarCanal();
            var sut = CriarConsumer(service.Object, channel.Object);
            var payload = JsonSerializer.SerializeToUtf8Bytes(new ProcessamentoVideoIniciado(Guid.NewGuid(), 1, Guid.NewGuid(), Guid.NewGuid(), DateTime.UtcNow), _jsonOptions);

            var task = InvocarTratarEntregaAsync(sut, CriarEntrega("video.processamento.iniciado", payload, 16), CancellationToken.None);

            await Task.Delay(100);
            channel.Verify(c => c.BasicAckAsync(It.IsAny<ulong>(), It.IsAny<bool>(), It.IsAny<CancellationToken>()), Times.Never);

            tcs.SetResult(true);
            await task;

            channel.Verify(c => c.BasicAckAsync(16, false, It.IsAny<CancellationToken>()), Times.Once);
        }

        [Fact]
        public async Task EventoInvalidoOuNaoEncontrado_NackSemRequeue()
        {
            var service = new Mock<IProcessamentoVideoEventService>();
            service.SetupSequence(s => s.TratarAsync(It.IsAny<ProcessamentoVideoIniciado>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync(ResultadoTratamentoProcessamentoVideo.VersaoInvalida)
                .ReturnsAsync(ResultadoTratamentoProcessamentoVideo.NaoEncontradoOuProprietarioDivergente);

            var channel = CriarCanal();
            var sut = CriarConsumer(service.Object, channel.Object);
            var payload = JsonSerializer.SerializeToUtf8Bytes(new ProcessamentoVideoIniciado(Guid.NewGuid(), 1, Guid.NewGuid(), Guid.NewGuid(), DateTime.UtcNow), _jsonOptions);

            await InvocarTratarEntregaAsync(sut, CriarEntrega("video.processamento.iniciado", payload, 17), CancellationToken.None);
            await InvocarTratarEntregaAsync(sut, CriarEntrega("video.processamento.iniciado", payload, 18), CancellationToken.None);

            channel.Verify(c => c.BasicNackAsync(17, false, false, It.IsAny<CancellationToken>()), Times.Once);
            channel.Verify(c => c.BasicNackAsync(18, false, false, It.IsAny<CancellationToken>()), Times.Once);
        }

        [Fact]
        public async Task FalhaPersistencia_NackComRequeue()
        {
            var service = new Mock<IProcessamentoVideoEventService>();
            service.Setup(s => s.TratarAsync(It.IsAny<ProcessamentoVideoIniciado>(), It.IsAny<CancellationToken>()))
                .ThrowsAsync(new InvalidOperationException("falha banco"));

            var channel = CriarCanal();
            var sut = CriarConsumer(service.Object, channel.Object);
            var payload = JsonSerializer.SerializeToUtf8Bytes(new ProcessamentoVideoIniciado(Guid.NewGuid(), 1, Guid.NewGuid(), Guid.NewGuid(), DateTime.UtcNow), _jsonOptions);

            await InvocarTratarEntregaAsync(sut, CriarEntrega("video.processamento.iniciado", payload, 19), CancellationToken.None);

            channel.Verify(c => c.BasicNackAsync(19, false, true, It.IsAny<CancellationToken>()), Times.Once);
        }

        [Fact]
        public async Task CancelamentoHost_SemAckSemNack()
        {
            var service = new Mock<IProcessamentoVideoEventService>();
            var channel = CriarCanal();
            var sut = CriarConsumer(service.Object, channel.Object);
            var payload = JsonSerializer.SerializeToUtf8Bytes(new ProcessamentoVideoIniciado(Guid.NewGuid(), 1, Guid.NewGuid(), Guid.NewGuid(), DateTime.UtcNow), _jsonOptions);

            using var cts = new CancellationTokenSource();
            cts.Cancel();

            await InvocarTratarEntregaAsync(sut, CriarEntrega("video.processamento.iniciado", payload, 20), cts.Token);

            channel.Verify(c => c.BasicAckAsync(It.IsAny<ulong>(), It.IsAny<bool>(), It.IsAny<CancellationToken>()), Times.Never);
            channel.Verify(c => c.BasicNackAsync(It.IsAny<ulong>(), It.IsAny<bool>(), It.IsAny<bool>(), It.IsAny<CancellationToken>()), Times.Never);
        }

        private RabbitMqVideoStatusConsumer CriarConsumer(IProcessamentoVideoEventService service, IChannel channel)
        {
            var provider = new Mock<IServiceProvider>();
            provider.Setup(p => p.GetService(typeof(IProcessamentoVideoEventService))).Returns(service);

            var scope = new Mock<IServiceScope>();
            scope.SetupGet(s => s.ServiceProvider).Returns(provider.Object);

            var scopeFactory = new Mock<IServiceScopeFactory>();
            scopeFactory.Setup(s => s.CreateScope()).Returns(scope.Object);

            var sut = new RabbitMqVideoStatusConsumer(
                scopeFactory.Object,
                Options.Create(new RabbitMqOptions()),
                Options.Create(new RabbitMqStatusConsumerOptions { Enabled = true }),
                Mock.Of<ILogger<RabbitMqVideoStatusConsumer>>());

            typeof(RabbitMqVideoStatusConsumer)
                .GetField("_channel", BindingFlags.NonPublic | BindingFlags.Instance)!
                .SetValue(sut, channel);

            return sut;
        }

        private static Mock<IChannel> CriarCanal()
        {
            var channel = new Mock<IChannel>();
            channel.SetupGet(c => c.IsOpen).Returns(true);
            channel.Setup(c => c.BasicAckAsync(It.IsAny<ulong>(), It.IsAny<bool>(), It.IsAny<CancellationToken>()))
                .Returns(ValueTask.CompletedTask);
            channel.Setup(c => c.BasicNackAsync(It.IsAny<ulong>(), It.IsAny<bool>(), It.IsAny<bool>(), It.IsAny<CancellationToken>()))
                .Returns(ValueTask.CompletedTask);
            return channel;
        }

        private static BasicDeliverEventArgs CriarEntrega(string routingKey, byte[] body, ulong deliveryTag)
        {
            return new BasicDeliverEventArgs(
                consumerTag: "consumer",
                deliveryTag: deliveryTag,
                redelivered: false,
                exchange: "frameflow.events",
                routingKey: routingKey,
                properties: new BasicProperties(),
                body: body,
                cancellationToken: CancellationToken.None);
        }

        private static async Task InvocarTratarEntregaAsync(RabbitMqVideoStatusConsumer sut, BasicDeliverEventArgs entrega, CancellationToken cancellationToken)
        {
            var metodo = typeof(RabbitMqVideoStatusConsumer).GetMethod("TratarEntregaAsync", BindingFlags.NonPublic | BindingFlags.Instance);
            Assert.NotNull(metodo);

            var task = (Task)metodo!.Invoke(sut, [entrega, cancellationToken])!;
            await task;
        }
    }
}
