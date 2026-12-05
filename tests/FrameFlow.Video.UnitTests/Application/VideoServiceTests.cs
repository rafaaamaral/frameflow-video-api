using FrameFlow.Video.Application.Common.Interfaces;
using FrameFlow.Video.Application.Exceptions;
using FrameFlow.Video.Application.Interfaces.Repositories;
using FrameFlow.Video.Application.Interfaces.Services;
using FrameFlow.Video.Application.Services.Videos;
using FrameFlow.Video.Application.Services.Videos.DTOs;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Moq;
using System.Text.RegularExpressions;
using VideoEntity = FrameFlow.Video.Domain.Aggregates.Videos.Video;

namespace FrameFlow.Video.UnitTests.Application
{
    public class VideoServiceTests
    {
        private const long Limite = 1024;

        private readonly Mock<IVideoRepository> _repositorio = new();
        private readonly Mock<IStorageService> _storage = new();
        private readonly Mock<IEventPublisher> _publisher = new();
        private readonly Mock<IUsuarioLogadoService> _usuario = new();
        private readonly Mock<ILogger<VideoService>> _logger = new();
        private readonly Guid _usuarioCode = Guid.NewGuid();

        public VideoServiceTests()
        {
            _usuario.SetupGet(u => u.UniqueCode).Returns(_usuarioCode);
        }

        private VideoService CriarService(long limite = Limite) =>
            new(_repositorio.Object, _storage.Object, _publisher.Object, _usuario.Object,
                Options.Create(new UploadVideoOptions { MaxFileSizeBytes = limite }), _logger.Object);

        private static ArquivoVideoModel Arquivo(byte[] dados, string nome = "video.mp4", string contentType = "video/mp4") =>
            new(new MemoryStream(dados), nome, contentType, dados.Length);

        // Upload válido

        [Theory]
        [InlineData("video.mp4", "video/mp4", ".mp4")]
        [InlineData("video.MOV", "video/quicktime", ".mov")]
        [InlineData("video.avi", "video/x-msvideo", ".avi")]
        [InlineData("video.mkv", "video/x-matroska; charset=binary", ".mkv")]
        public async Task Enviar_ArquivoValido_ArmazenaPersisteERetornaModelo(string nome, string contentType, string extensao)
        {
            var dados = extensao switch
            {
                ".mp4" => ArquivosFake.Mp4(),
                ".mov" => ArquivosFake.Mov(),
                ".avi" => ArquivosFake.Avi(),
                _ => ArquivosFake.Mkv()
            };
            VideoEntity? persistido = null;
            string? chave = null;
            _storage.Setup(s => s.EnviarAsync(It.IsAny<string>(), It.IsAny<Stream>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
                .Callback<string, Stream, string, CancellationToken>((k, _, _, _) => chave = k)
                .Returns(Task.CompletedTask);
            _repositorio.Setup(r => r.AdicionarAsync(It.IsAny<VideoEntity>(), It.IsAny<CancellationToken>()))
                .Callback<VideoEntity, CancellationToken>((v, _) => persistido = v)
                .Returns(Task.CompletedTask);

            var resultado = await CriarService().EnviarAsync(Arquivo(dados, nome, contentType), CancellationToken.None);

            Assert.NotNull(persistido);
            Assert.Equal(persistido!.UniqueCode, resultado.UniqueCode);
            Assert.Equal(nome, resultado.NomeOriginal);
            Assert.Equal(dados.Length, resultado.TamanhoBytes);
            Assert.Equal("Pendente", resultado.Status);
            Assert.Equal(_usuarioCode, persistido.UsuarioUniqueCode);
            Assert.Equal(chave, persistido.StorageKey);
            Assert.EndsWith(extensao, chave);
            _storage.Verify(s => s.EnviarAsync(chave!, It.IsAny<Stream>(), contentType.Split(';')[0], It.IsAny<CancellationToken>()), Times.Once);
        }

        [Fact]
        public async Task Enviar_ArquivoValido_StorageKeySeguraEUnica()
        {
            var chaves = new List<string>();
            _storage.Setup(s => s.EnviarAsync(It.IsAny<string>(), It.IsAny<Stream>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
                .Callback<string, Stream, string, CancellationToken>((k, _, _, _) => chaves.Add(k))
                .Returns(Task.CompletedTask);
            var service = CriarService();

            await service.EnviarAsync(Arquivo(ArquivosFake.Mp4(), "../../etc/passwd/malicioso.mp4"), CancellationToken.None);
            await service.EnviarAsync(Arquivo(ArquivosFake.Mp4(), "../../etc/passwd/malicioso.mp4"), CancellationToken.None);

            Assert.Equal(2, chaves.Distinct().Count());
            foreach (var chave in chaves)
            {
                Assert.Matches(new Regex($"^{_usuarioCode}/[0-9a-f]{{8}}-[0-9a-f]{{4}}-[0-9a-f]{{4}}-[0-9a-f]{{4}}-[0-9a-f]{{12}}\\.mp4$"), chave);
                Assert.DoesNotContain("malicioso", chave);
                Assert.DoesNotContain("..", chave);
            }
        }

        [Fact]
        public async Task Enviar_ArquivoValido_PosicionaStreamNoInicioParaOStorage()
        {
            long? posicao = null;
            _storage.Setup(s => s.EnviarAsync(It.IsAny<string>(), It.IsAny<Stream>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
                .Callback<string, Stream, string, CancellationToken>((_, s, _, _) => posicao = s.Position)
                .Returns(Task.CompletedTask);

            await CriarService().EnviarAsync(Arquivo(ArquivosFake.Mp4()), CancellationToken.None);

            Assert.Equal(0, posicao);
        }

        [Fact]
        public async Task Enviar_PropagaCancellationToken()
        {
            using var cts = new CancellationTokenSource();

            await CriarService().EnviarAsync(Arquivo(ArquivosFake.Mp4()), cts.Token);

            _storage.Verify(s => s.EnviarAsync(It.IsAny<string>(), It.IsAny<Stream>(), It.IsAny<string>(), cts.Token), Times.Once);
            _repositorio.Verify(r => r.AdicionarAsync(It.IsAny<VideoEntity>(), cts.Token), Times.Once);
        }

        // Usuário

        [Fact]
        public async Task Enviar_UsuarioNaoAutenticado_LancaExcecaoSemEfeitosColaterais()
        {
            _usuario.SetupGet(u => u.UniqueCode).Returns((Guid?)null);

            await Assert.ThrowsAsync<UsuarioNaoAutenticadoException>(() =>
                CriarService().EnviarAsync(Arquivo(ArquivosFake.Mp4()), CancellationToken.None));

            NenhumEfeito();
        }

        // Validações

        [Fact]
        public async Task Enviar_ArquivoNulo_LancaArquivoInvalido()
        {
            await Assert.ThrowsAsync<ArquivoInvalidoException>(() =>
                CriarService().EnviarAsync(null!, CancellationToken.None));
            NenhumEfeito();
        }

        [Fact]
        public async Task Enviar_ArquivoVazio_LancaArquivoInvalido()
        {
            await Assert.ThrowsAsync<ArquivoInvalidoException>(() =>
                CriarService().EnviarAsync(Arquivo([]), CancellationToken.None));
            NenhumEfeito();
        }

        [Fact]
        public async Task Enviar_ArquivoAcimaDoLimite_LancaArquivoExcedeLimite()
        {
            await Assert.ThrowsAsync<ArquivoExcedeLimiteException>(() =>
                CriarService().EnviarAsync(Arquivo(ArquivosFake.Mp4((int)Limite + 1)), CancellationToken.None));
            NenhumEfeito();
        }

        [Fact]
        public async Task Enviar_ArquivoNoLimiteExato_EhAceito()
        {
            var resultado = await CriarService().EnviarAsync(Arquivo(ArquivosFake.Mp4((int)Limite)), CancellationToken.None);

            Assert.Equal(Limite, resultado.TamanhoBytes);
        }

        [Fact]
        public async Task Enviar_LimiteInvalido_UsaLimitePadrao()
        {
            var resultado = await CriarService(0).EnviarAsync(Arquivo(ArquivosFake.Mp4(5000)), CancellationToken.None);

            Assert.Equal(5000, resultado.TamanhoBytes);
        }

        [Theory]
        [InlineData("video.exe")]
        [InlineData("video.txt")]
        [InlineData("video")]
        [InlineData("video.mp4.exe")]
        public async Task Enviar_ExtensaoNaoPermitida_LancaFormatoNaoSuportado(string nome)
        {
            await Assert.ThrowsAsync<FormatoNaoSuportadoException>(() =>
                CriarService().EnviarAsync(Arquivo(ArquivosFake.Mp4(), nome), CancellationToken.None));
            NenhumEfeito();
        }

        [Theory]
        [InlineData("video.mp4", "video/quicktime")]
        [InlineData("video.mp4", "application/octet-stream")]
        [InlineData("video.mov", "video/mp4")]
        [InlineData("video.avi", "")]
        public async Task Enviar_ContentTypeIncompativel_LancaFormatoNaoSuportado(string nome, string contentType)
        {
            await Assert.ThrowsAsync<FormatoNaoSuportadoException>(() =>
                CriarService().EnviarAsync(Arquivo(ArquivosFake.Mp4(), nome, contentType), CancellationToken.None));
            NenhumEfeito();
        }

        [Theory]
        [InlineData("video.mp4", "video/mp4")]
        [InlineData("video.mov", "video/quicktime")]
        [InlineData("video.avi", "video/x-msvideo")]
        [InlineData("video.mkv", "video/x-matroska")]
        public async Task Enviar_AssinaturaInvalida_LancaArquivoInvalido(string nome, string contentType)
        {
            await Assert.ThrowsAsync<ArquivoInvalidoException>(() =>
                CriarService().EnviarAsync(Arquivo(ArquivosFake.Texto(), nome, contentType), CancellationToken.None));
            NenhumEfeito();
        }

        [Fact]
        public async Task Enviar_AssinaturaDeOutroFormato_LancaArquivoInvalido()
        {
            await Assert.ThrowsAsync<ArquivoInvalidoException>(() =>
                CriarService().EnviarAsync(Arquivo(ArquivosFake.Avi(), "video.mp4", "video/mp4"), CancellationToken.None));
            NenhumEfeito();
        }

        [Fact]
        public async Task Enviar_ArquivoMenorQueAssinatura_LancaArquivoInvalido()
        {
            await Assert.ThrowsAsync<ArquivoInvalidoException>(() =>
                CriarService().EnviarAsync(Arquivo([1, 2, 3]), CancellationToken.None));
            NenhumEfeito();
        }

        [Fact]
        public async Task Enviar_StreamNaoSeekable_LancaArquivoInvalido()
        {
            var dados = ArquivosFake.Mp4();
            var stream = new StreamNaoSeekable(dados);

            await Assert.ThrowsAsync<ArquivoInvalidoException>(() =>
                CriarService().EnviarAsync(new ArquivoVideoModel(stream, "video.mp4", "video/mp4", dados.Length), CancellationToken.None));
        }

        [Theory]
        [InlineData("   ")]
        [InlineData("...")]
        [InlineData("<>:|?*")]
        public async Task Enviar_NomeInvalidoAposSanitizacao_LancaExcecaoDeValidacao(string nome)
        {
            await Assert.ThrowsAsync<ArquivoInvalidoException>(() =>
                CriarService().EnviarAsync(Arquivo(ArquivosFake.Mp4(), nome), CancellationToken.None));
            NenhumEfeito();
        }

        // Sanitização

        [Theory]
        [InlineData("../../etc/meu video.mp4", "meu video.mp4")]
        [InlineData("C:\\Users\\x\\video.mp4", "video.mp4")]
        [InlineData("vi<d>e:o|?*.mp4", "video.mp4")]
        [InlineData("vid\u0001eo\n.mp4", "video.mp4")]
        [InlineData("  video.mp4  ", "video.mp4")]
        public async Task Enviar_NomeComCaracteresPerigosos_SanitizaNomeOriginal(string nome, string esperado)
        {
            var resultado = await CriarService().EnviarAsync(Arquivo(ArquivosFake.Mp4(), nome), CancellationToken.None);

            Assert.Equal(esperado, resultado.NomeOriginal);
        }

        [Fact]
        public async Task Enviar_NomeMuitoLongo_TruncaPreservandoExtensao()
        {
            var nome = new string('a', 400) + ".mp4";

            var resultado = await CriarService().EnviarAsync(Arquivo(ArquivosFake.Mp4(), nome), CancellationToken.None);

            Assert.Equal(255, resultado.NomeOriginal.Length);
            Assert.EndsWith(".mp4", resultado.NomeOriginal);
        }

        [Fact]
        public async Task Enviar_NomeLongoComExtensaoGigante_LancaFormatoNaoSuportado()
        {
            var nome = "video.mp4" + new string('b', 300);

            await Assert.ThrowsAsync<FormatoNaoSuportadoException>(() =>
                CriarService().EnviarAsync(Arquivo(ArquivosFake.Mp4(), nome), CancellationToken.None));
        }

        // Falhas

        [Fact]
        public async Task Enviar_FalhaNoStorage_NaoPersisteNemCompensa()
        {
            var erro = new ArmazenamentoException("falha");
            _storage.Setup(s => s.EnviarAsync(It.IsAny<string>(), It.IsAny<Stream>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
                .ThrowsAsync(erro);

            var ex = await Assert.ThrowsAsync<ArmazenamentoException>(() =>
                CriarService().EnviarAsync(Arquivo(ArquivosFake.Mp4()), CancellationToken.None));

            Assert.Same(erro, ex);
            _repositorio.Verify(r => r.AdicionarAsync(It.IsAny<VideoEntity>(), It.IsAny<CancellationToken>()), Times.Never);
            _storage.Verify(s => s.ExcluirAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
        }

        [Fact]
        public async Task Enviar_FalhaNaPersistencia_ExcluiObjetoERelancaExcecaoOriginal()
        {
            var erro = new InvalidOperationException("banco indisponivel");
            string? chave = null;
            _storage.Setup(s => s.EnviarAsync(It.IsAny<string>(), It.IsAny<Stream>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
                .Callback<string, Stream, string, CancellationToken>((k, _, _, _) => chave = k)
                .Returns(Task.CompletedTask);
            _repositorio.Setup(r => r.AdicionarAsync(It.IsAny<VideoEntity>(), It.IsAny<CancellationToken>())).ThrowsAsync(erro);

            var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
                CriarService().EnviarAsync(Arquivo(ArquivosFake.Mp4()), CancellationToken.None));

            Assert.Same(erro, ex);
            _storage.Verify(s => s.ExcluirAsync(chave!, It.IsAny<CancellationToken>()), Times.Once);
        }

        [Fact]
        public async Task Enviar_FalhaNaPersistenciaComRequisicaoCancelada_AindaExcluiObjeto()
        {
            using var cts = new CancellationTokenSource();
            _repositorio.Setup(r => r.AdicionarAsync(It.IsAny<VideoEntity>(), It.IsAny<CancellationToken>()))
                .Returns(() => { cts.Cancel(); return Task.FromCanceled(cts.Token); });

            await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
                CriarService().EnviarAsync(Arquivo(ArquivosFake.Mp4()), cts.Token));

            _storage.Verify(s => s.ExcluirAsync(It.IsAny<string>(), CancellationToken.None), Times.Once);
        }

        [Fact]
        public async Task Enviar_FalhaNaCompensacao_PreservaExcecaoOriginalERegistraLog()
        {
            var erroPersistencia = new InvalidOperationException("banco indisponivel");
            var erroCompensacao = new ArmazenamentoException("falha ao excluir");
            _repositorio.Setup(r => r.AdicionarAsync(It.IsAny<VideoEntity>(), It.IsAny<CancellationToken>())).ThrowsAsync(erroPersistencia);
            _storage.Setup(s => s.ExcluirAsync(It.IsAny<string>(), It.IsAny<CancellationToken>())).ThrowsAsync(erroCompensacao);
            _logger.Setup(l => l.IsEnabled(It.IsAny<LogLevel>())).Returns(true);

            var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
                CriarService().EnviarAsync(Arquivo(ArquivosFake.Mp4()), CancellationToken.None));

            Assert.Same(erroPersistencia, ex);
            _logger.Verify(l => l.Log(
                LogLevel.Error,
                It.IsAny<EventId>(),
                It.IsAny<It.IsAnyType>(),
                erroCompensacao,
                It.IsAny<Func<It.IsAnyType, Exception?, string>>()), Times.Once);
        }

        private void NenhumEfeito()
        {
            _storage.Verify(s => s.EnviarAsync(It.IsAny<string>(), It.IsAny<Stream>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
            _repositorio.Verify(r => r.AdicionarAsync(It.IsAny<VideoEntity>(), It.IsAny<CancellationToken>()), Times.Never);
        }

        private sealed class StreamNaoSeekable : MemoryStream
        {
            public StreamNaoSeekable(byte[] dados) : base(dados) { }
            public override bool CanSeek => false;
        }
    }
}
