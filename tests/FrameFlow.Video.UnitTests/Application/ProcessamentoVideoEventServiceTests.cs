using FrameFlow.Video.Application.Events;
using FrameFlow.Video.Application.Interfaces.Repositories;
using FrameFlow.Video.Application.Services.Videos;
using FrameFlow.Video.Application.Services.Videos.DTOs;
using Microsoft.Extensions.Logging;
using Moq;
using VideoEntity = FrameFlow.Video.Domain.Aggregates.Videos.Video;

namespace FrameFlow.Video.UnitTests.Application
{
    public class ProcessamentoVideoEventServiceTests
    {
        private readonly Mock<IVideoRepository> _repositorio = new();
        private readonly Mock<ILogger<ProcessamentoVideoEventService>> _logger = new();

        private readonly Guid _videoUniqueCode = Guid.NewGuid();
        private readonly Guid _usuarioUniqueCode = Guid.NewGuid();

        private ProcessamentoVideoEventService CriarService() =>
            new(_repositorio.Object, _logger.Object);

        private VideoEntity CriarVideoPendente() =>
            VideoEntity.Criar(_videoUniqueCode, _usuarioUniqueCode, "video.mp4", "video/mp4", 1024, $"{_usuarioUniqueCode:D}/{_videoUniqueCode:D}.mp4");

        [Fact]
        public async Task Tratar_Iniciado_AlteraStatusEAtualiza()
        {
            var video = CriarVideoPendente();
            _repositorio.Setup(r => r.ObterPorUniqueCodesAsync(_videoUniqueCode, _usuarioUniqueCode, It.IsAny<CancellationToken>()))
                .ReturnsAsync(video);
            _repositorio.Setup(r => r.AtualizarAsync(video, It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);
            var sut = CriarService();

            var resultado = await sut.TratarAsync(
                new ProcessamentoVideoIniciado(Guid.NewGuid(), ProcessamentoVideoIniciado.VersaoAtual, _videoUniqueCode, _usuarioUniqueCode, DateTime.UtcNow),
                CancellationToken.None);

            Assert.Equal(ResultadoTratamentoProcessamentoVideo.Alterado, resultado);
            Assert.Equal(FrameFlow.Video.Domain.Aggregates.Videos.StatusVideo.Processando, video.Status);
            _repositorio.Verify(r => r.AtualizarAsync(video, It.IsAny<CancellationToken>()), Times.Once);
        }

        [Fact]
        public async Task Tratar_Concluido_PersisteMetadados()
        {
            var video = CriarVideoPendente();
            _repositorio.Setup(r => r.ObterPorUniqueCodesAsync(_videoUniqueCode, _usuarioUniqueCode, It.IsAny<CancellationToken>()))
                .ReturnsAsync(video);
            _repositorio.Setup(r => r.AtualizarAsync(video, It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);
            var dataOcorrencia = DateTime.UtcNow;
            var storageKeyZip = $"{_usuarioUniqueCode:D}/{_videoUniqueCode:D}.zip";
            var sut = CriarService();

            var resultado = await sut.TratarAsync(
                new ProcessamentoVideoConcluido(Guid.NewGuid(), ProcessamentoVideoConcluido.VersaoAtual, _videoUniqueCode, _usuarioUniqueCode, dataOcorrencia, storageKeyZip, 10, 2048),
                CancellationToken.None);

            Assert.Equal(ResultadoTratamentoProcessamentoVideo.Alterado, resultado);
            Assert.Equal(FrameFlow.Video.Domain.Aggregates.Videos.StatusVideo.Concluido, video.Status);
            Assert.Equal(storageKeyZip, video.StorageKeyZip);
            Assert.Equal(10, video.TotalFrames);
            Assert.Equal(2048, video.TamanhoZipBytes);
            Assert.Equal(dataOcorrencia, video.DataFimProcessamento);
        }

        [Fact]
        public async Task Tratar_Falhou_PersisteDadosErro()
        {
            var video = CriarVideoPendente();
            _repositorio.Setup(r => r.ObterPorUniqueCodesAsync(_videoUniqueCode, _usuarioUniqueCode, It.IsAny<CancellationToken>()))
                .ReturnsAsync(video);
            _repositorio.Setup(r => r.AtualizarAsync(video, It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);
            var dataOcorrencia = DateTime.UtcNow;
            var sut = CriarService();

            var resultado = await sut.TratarAsync(
                new ProcessamentoVideoFalhou(Guid.NewGuid(), ProcessamentoVideoFalhou.VersaoAtual, _videoUniqueCode, _usuarioUniqueCode, dataOcorrencia, "PROC-001", "erro"),
                CancellationToken.None);

            Assert.Equal(ResultadoTratamentoProcessamentoVideo.Alterado, resultado);
            Assert.Equal(FrameFlow.Video.Domain.Aggregates.Videos.StatusVideo.Erro, video.Status);
            Assert.Equal("PROC-001", video.CodigoErro);
            Assert.Equal("erro", video.MensagemErro);
            Assert.Equal(dataOcorrencia, video.DataFimProcessamento);
        }

        [Fact]
        public async Task Tratar_ConsultaPorVideoEProprietario()
        {
            var video = CriarVideoPendente();
            _repositorio.Setup(r => r.ObterPorUniqueCodesAsync(_videoUniqueCode, _usuarioUniqueCode, It.IsAny<CancellationToken>()))
                .ReturnsAsync(video);
            _repositorio.Setup(r => r.AtualizarAsync(video, It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);
            var sut = CriarService();

            await sut.TratarAsync(
                new ProcessamentoVideoIniciado(Guid.NewGuid(), ProcessamentoVideoIniciado.VersaoAtual, _videoUniqueCode, _usuarioUniqueCode, DateTime.UtcNow),
                CancellationToken.None);

            _repositorio.Verify(r => r.ObterPorUniqueCodesAsync(_videoUniqueCode, _usuarioUniqueCode, It.IsAny<CancellationToken>()), Times.Once);
        }

        [Fact]
        public async Task Tratar_VideoInexistenteOuProprietarioDivergente_NaoAltera()
        {
            _repositorio.Setup(r => r.ObterPorUniqueCodesAsync(_videoUniqueCode, _usuarioUniqueCode, It.IsAny<CancellationToken>()))
                .ReturnsAsync((VideoEntity?)null);
            var sut = CriarService();

            var resultado = await sut.TratarAsync(
                new ProcessamentoVideoConcluido(Guid.NewGuid(), ProcessamentoVideoConcluido.VersaoAtual, _videoUniqueCode, _usuarioUniqueCode, DateTime.UtcNow, $"{_usuarioUniqueCode:D}/{_videoUniqueCode:D}.zip", 1, 1),
                CancellationToken.None);

            Assert.Equal(ResultadoTratamentoProcessamentoVideo.NaoEncontradoOuProprietarioDivergente, resultado);
            _repositorio.Verify(r => r.AtualizarAsync(It.IsAny<VideoEntity>(), It.IsAny<CancellationToken>()), Times.Never);
        }

        [Fact]
        public async Task Tratar_EventoDuplicado_NaoPersisteNovamente()
        {
            var video = CriarVideoPendente();
            var dataInicio = DateTime.UtcNow;
            video.IniciarProcessamento(dataInicio);
            _repositorio.Setup(r => r.ObterPorUniqueCodesAsync(_videoUniqueCode, _usuarioUniqueCode, It.IsAny<CancellationToken>()))
                .ReturnsAsync(video);
            var sut = CriarService();

            var resultado = await sut.TratarAsync(
                new ProcessamentoVideoIniciado(Guid.NewGuid(), ProcessamentoVideoIniciado.VersaoAtual, _videoUniqueCode, _usuarioUniqueCode, dataInicio.AddSeconds(1)),
                CancellationToken.None);

            Assert.Equal(ResultadoTratamentoProcessamentoVideo.Ignorado, resultado);
            _repositorio.Verify(r => r.AtualizarAsync(It.IsAny<VideoEntity>(), It.IsAny<CancellationToken>()), Times.Never);
        }

        [Fact]
        public async Task Tratar_EventoConflitante_NaoAlteraDados()
        {
            var video = CriarVideoPendente();
            var dataFim = DateTime.UtcNow;
            var storageKeyZip = $"{_usuarioUniqueCode:D}/{_videoUniqueCode:D}.zip";
            video.ConcluirProcessamento(storageKeyZip, 15, 4096, dataFim);

            _repositorio.Setup(r => r.ObterPorUniqueCodesAsync(_videoUniqueCode, _usuarioUniqueCode, It.IsAny<CancellationToken>()))
                .ReturnsAsync(video);
            var sut = CriarService();

            var resultado = await sut.TratarAsync(
                new ProcessamentoVideoFalhou(Guid.NewGuid(), ProcessamentoVideoFalhou.VersaoAtual, _videoUniqueCode, _usuarioUniqueCode, dataFim.AddSeconds(1), "ERR-1", "falha"),
                CancellationToken.None);

            Assert.Equal(ResultadoTratamentoProcessamentoVideo.Conflito, resultado);
            Assert.Equal(FrameFlow.Video.Domain.Aggregates.Videos.StatusVideo.Concluido, video.Status);
            Assert.Equal(storageKeyZip, video.StorageKeyZip);
            Assert.Equal(15, video.TotalFrames);
            _repositorio.Verify(r => r.AtualizarAsync(It.IsAny<VideoEntity>(), It.IsAny<CancellationToken>()), Times.Never);
        }

        [Fact]
        public async Task Tratar_VersaoInvalida_OuIdentificadorInvalido()
        {
            var sut = CriarService();

            var versaoInvalida = await sut.TratarAsync(
                new ProcessamentoVideoIniciado(Guid.NewGuid(), 999, _videoUniqueCode, _usuarioUniqueCode, DateTime.UtcNow),
                CancellationToken.None);

            var identificadorInvalido = await sut.TratarAsync(
                new ProcessamentoVideoFalhou(Guid.NewGuid(), ProcessamentoVideoFalhou.VersaoAtual, Guid.Empty, _usuarioUniqueCode, DateTime.UtcNow, "COD", "msg"),
                CancellationToken.None);

            Assert.Equal(ResultadoTratamentoProcessamentoVideo.VersaoInvalida, versaoInvalida);
            Assert.Equal(ResultadoTratamentoProcessamentoVideo.DadosInvalidos, identificadorInvalido);
            _repositorio.Verify(r => r.ObterPorUniqueCodesAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Never);
        }

        [Fact]
        public async Task Tratar_PropagaFalhaPersistencia()
        {
            var video = CriarVideoPendente();
            _repositorio.Setup(r => r.ObterPorUniqueCodesAsync(_videoUniqueCode, _usuarioUniqueCode, It.IsAny<CancellationToken>()))
                .ReturnsAsync(video);
            _repositorio.Setup(r => r.AtualizarAsync(video, It.IsAny<CancellationToken>()))
                .ThrowsAsync(new InvalidOperationException("falha banco"));
            var sut = CriarService();

            await Assert.ThrowsAsync<InvalidOperationException>(() =>
                sut.TratarAsync(
                    new ProcessamentoVideoIniciado(Guid.NewGuid(), ProcessamentoVideoIniciado.VersaoAtual, _videoUniqueCode, _usuarioUniqueCode, DateTime.UtcNow),
                    CancellationToken.None));
        }

        [Fact]
        public async Task Tratar_PropagaCancelamento()
        {
            using var cts = new CancellationTokenSource();
            cts.Cancel();

            _repositorio.Setup(r => r.ObterPorUniqueCodesAsync(_videoUniqueCode, _usuarioUniqueCode, cts.Token))
                .ThrowsAsync(new OperationCanceledException(cts.Token));

            var sut = CriarService();

            await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
                sut.TratarAsync(
                    new ProcessamentoVideoIniciado(Guid.NewGuid(), ProcessamentoVideoIniciado.VersaoAtual, _videoUniqueCode, _usuarioUniqueCode, DateTime.UtcNow),
                    cts.Token));
        }
    }
}
