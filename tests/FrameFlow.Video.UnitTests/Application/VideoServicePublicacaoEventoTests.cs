using FrameFlow.Video.Application.Common.Interfaces;
using FrameFlow.Video.Application.Events;
using FrameFlow.Video.Application.Exceptions;
using FrameFlow.Video.Application.Interfaces.Repositories;
using FrameFlow.Video.Application.Interfaces.Services;
using FrameFlow.Video.Application.Services.Videos;
using FrameFlow.Video.Application.Services.Videos.DTOs;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Moq;
using VideoEntity = FrameFlow.Video.Domain.Aggregates.Videos.Video;

namespace FrameFlow.Video.UnitTests.Application
{
    public class VideoServicePublicacaoEventoTests
    {
        private readonly Mock<IVideoRepository> _repositorio = new();
        private readonly Mock<IStorageService> _storage = new();
        private readonly Mock<IEventPublisher> _publisher = new();
        private readonly Mock<IUsuarioLogadoService> _usuario = new();
        private readonly Mock<ILogger<VideoService>> _logger = new();
        private readonly Guid _usuarioCode = Guid.NewGuid();

        public VideoServicePublicacaoEventoTests()
        {
            _usuario.SetupGet(u => u.UniqueCode).Returns(_usuarioCode);
            _logger.Setup(l => l.IsEnabled(It.IsAny<LogLevel>())).Returns(true);
        }

        private VideoService CriarService() =>
            new(_repositorio.Object, _storage.Object, _publisher.Object, _usuario.Object,
                Options.Create(new UploadVideoOptions { MaxFileSizeBytes = 1024 }), _logger.Object);

        private static ArquivoVideoModel Arquivo(byte[]? dados = null, string nome = "video.mp4")
        {
            dados ??= ArquivosFake.Mp4();
            return new(new MemoryStream(dados), nome, "video/mp4", dados.Length);
        }

        private void SetupPublisherCapturando(List<ProcessamentoVideoSolicitado> eventos) =>
            _publisher.Setup(p => p.PublishAsync(It.IsAny<ProcessamentoVideoSolicitado>(), It.IsAny<CancellationToken>()))
                .Callback<ProcessamentoVideoSolicitado, CancellationToken>((e, _) => eventos.Add(e))
                .Returns(Task.CompletedTask);

        private void NenhumaPublicacao() =>
            _publisher.Verify(p => p.PublishAsync(It.IsAny<It.IsAnyType>(), It.IsAny<CancellationToken>()), Times.Never);

        [Fact]
        public async Task Enviar_UploadValido_PublicaExatamenteUmEvento()
        {
            var eventos = new List<ProcessamentoVideoSolicitado>();
            SetupPublisherCapturando(eventos);

            await CriarService().EnviarAsync(Arquivo(), CancellationToken.None);

            Assert.Single(eventos);
            _publisher.Verify(p => p.PublishAsync(It.IsAny<ProcessamentoVideoSolicitado>(), It.IsAny<CancellationToken>()), Times.Once);
        }

        [Fact]
        public async Task Enviar_UploadValido_EventoPossuiTodosOsCampos()
        {
            var eventos = new List<ProcessamentoVideoSolicitado>();
            SetupPublisherCapturando(eventos);
            VideoEntity? persistido = null;
            _repositorio.Setup(r => r.AdicionarAsync(It.IsAny<VideoEntity>(), It.IsAny<CancellationToken>()))
                .Callback<VideoEntity, CancellationToken>((v, _) => persistido = v)
                .Returns(Task.CompletedTask);
            var antes = DateTime.UtcNow;

            var resultado = await CriarService().EnviarAsync(Arquivo(nome: "meu video.mp4"), CancellationToken.None);

            var evento = Assert.Single(eventos);
            Assert.NotEqual(Guid.Empty, evento.EventId);
            Assert.Equal(1, evento.EventVersion);
            Assert.Equal(ProcessamentoVideoSolicitado.VersaoAtual, evento.EventVersion);
            Assert.Equal(resultado.UniqueCode, evento.VideoUniqueCode);
            Assert.Equal(_usuarioCode, evento.UsuarioUniqueCode);
            Assert.Equal(persistido!.StorageKey, evento.StorageKey);
            Assert.Equal(resultado.NomeOriginal, evento.NomeOriginal);
            Assert.Equal(DateTimeKind.Utc, evento.DataOcorrencia.Kind);
            Assert.InRange(evento.DataOcorrencia, antes, DateTime.UtcNow);
        }

        [Fact]
        public async Task Enviar_UploadValido_PublicaSomenteAposPersistencia()
        {
            var ordem = new List<string>();
            _storage.Setup(s => s.EnviarAsync(It.IsAny<string>(), It.IsAny<Stream>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
                .Callback(() => ordem.Add("storage")).Returns(Task.CompletedTask);
            _repositorio.Setup(r => r.AdicionarAsync(It.IsAny<VideoEntity>(), It.IsAny<CancellationToken>()))
                .Callback(() => ordem.Add("banco")).Returns(Task.CompletedTask);
            _publisher.Setup(p => p.PublishAsync(It.IsAny<ProcessamentoVideoSolicitado>(), It.IsAny<CancellationToken>()))
                .Callback(() => ordem.Add("publicacao")).Returns(Task.CompletedTask);

            await CriarService().EnviarAsync(Arquivo(), CancellationToken.None);

            Assert.Equal(new[] { "storage", "banco", "publicacao" }, ordem);
        }

        [Fact]
        public async Task Enviar_UploadValido_PropagaCancellationTokenAoPublisher()
        {
            using var cts = new CancellationTokenSource();

            await CriarService().EnviarAsync(Arquivo(), cts.Token);

            _publisher.Verify(p => p.PublishAsync(It.IsAny<ProcessamentoVideoSolicitado>(), cts.Token), Times.Once);
        }

        [Fact]
        public async Task Enviar_FalhaDeValidacao_NaoPublicaEvento()
        {
            await Assert.ThrowsAsync<ArquivoInvalidoException>(() =>
                CriarService().EnviarAsync(Arquivo([]), CancellationToken.None));

            NenhumaPublicacao();
        }

        [Fact]
        public async Task Enviar_UsuarioNaoAutenticado_NaoPublicaEvento()
        {
            _usuario.SetupGet(u => u.UniqueCode).Returns((Guid?)null);

            await Assert.ThrowsAsync<UsuarioNaoAutenticadoException>(() =>
                CriarService().EnviarAsync(Arquivo(), CancellationToken.None));

            NenhumaPublicacao();
        }

        [Fact]
        public async Task Enviar_FalhaNoStorage_NaoPublicaEvento()
        {
            _storage.Setup(s => s.EnviarAsync(It.IsAny<string>(), It.IsAny<Stream>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
                .ThrowsAsync(new ArmazenamentoException("falha"));

            await Assert.ThrowsAsync<ArmazenamentoException>(() =>
                CriarService().EnviarAsync(Arquivo(), CancellationToken.None));

            NenhumaPublicacao();
        }

        [Fact]
        public async Task Enviar_FalhaNoBanco_NaoPublicaEvento()
        {
            _repositorio.Setup(r => r.AdicionarAsync(It.IsAny<VideoEntity>(), It.IsAny<CancellationToken>()))
                .ThrowsAsync(new InvalidOperationException("banco indisponivel"));

            await Assert.ThrowsAsync<InvalidOperationException>(() =>
                CriarService().EnviarAsync(Arquivo(), CancellationToken.None));

            NenhumaPublicacao();
        }

        [Fact]
        public async Task Enviar_FalhaNoPublisher_LancaPublicacaoEventoExceptionComCausa()
        {
            var erro = new InvalidOperationException("broker fora");
            _publisher.Setup(p => p.PublishAsync(It.IsAny<ProcessamentoVideoSolicitado>(), It.IsAny<CancellationToken>()))
                .ThrowsAsync(erro);

            var ex = await Assert.ThrowsAsync<PublicacaoEventoException>(() =>
                CriarService().EnviarAsync(Arquivo(), CancellationToken.None));

            Assert.Same(erro, ex.InnerException);
        }

        [Fact]
        public async Task Enviar_FalhaNoPublisher_RegistraErroENaoExcluiObjetoDoStorage()
        {
            _publisher.Setup(p => p.PublishAsync(It.IsAny<ProcessamentoVideoSolicitado>(), It.IsAny<CancellationToken>()))
                .ThrowsAsync(new InvalidOperationException("broker fora"));

            await Assert.ThrowsAsync<PublicacaoEventoException>(() =>
                CriarService().EnviarAsync(Arquivo(), CancellationToken.None));

            _storage.Verify(s => s.ExcluirAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
            _logger.Verify(l => l.Log(
                LogLevel.Error,
                It.IsAny<EventId>(),
                It.IsAny<It.IsAnyType>(),
                It.IsAny<InvalidOperationException>(),
                It.IsAny<Func<It.IsAnyType, Exception?, string>>()), Times.Once);
        }

        [Fact]
        public async Task Enviar_FalhaNoPublisher_PreservaRegistroPendente()
        {
            VideoEntity? persistido = null;
            _repositorio.Setup(r => r.AdicionarAsync(It.IsAny<VideoEntity>(), It.IsAny<CancellationToken>()))
                .Callback<VideoEntity, CancellationToken>((v, _) => persistido = v)
                .Returns(Task.CompletedTask);
            _publisher.Setup(p => p.PublishAsync(It.IsAny<ProcessamentoVideoSolicitado>(), It.IsAny<CancellationToken>()))
                .ThrowsAsync(new InvalidOperationException("broker fora"));

            await Assert.ThrowsAsync<PublicacaoEventoException>(() =>
                CriarService().EnviarAsync(Arquivo(), CancellationToken.None));

            Assert.NotNull(persistido);
            Assert.Equal("Pendente", persistido!.Status.ToString());
            _repositorio.Verify(r => r.AdicionarAsync(It.IsAny<VideoEntity>(), It.IsAny<CancellationToken>()), Times.Once);
        }
    }
}
