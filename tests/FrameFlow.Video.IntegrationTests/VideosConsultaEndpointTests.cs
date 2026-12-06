using Moq;
using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using VideoEntity = FrameFlow.Video.Domain.Aggregates.Videos.Video;

namespace FrameFlow.Video.IntegrationTests
{
    public class VideosConsultaEndpointTests : IClassFixture<ApiFactory>
    {
        private readonly ApiFactory _factory;
        private readonly HttpClient _client;
        private readonly Guid _usuarioA = Guid.NewGuid();
        private readonly Guid _usuarioB = Guid.NewGuid();

        public VideosConsultaEndpointTests(ApiFactory factory)
        {
            _factory = factory;
            _factory.Reiniciar();
            _client = factory.CreateClient();
        }

        [Fact]
        public async Task GetVideos_ComTokenValido_Retorna200()
        {
            var video1 = CriarVideoPendente(Guid.NewGuid(), _usuarioA);
            var video2 = CriarVideoConcluido(Guid.NewGuid(), _usuarioA);
            _factory.Repositorio.Setup(r => r.ListarPorUsuarioAsync(_usuarioA, It.IsAny<CancellationToken>()))
                .ReturnsAsync([video2, video1]);

            var resposta = await Get("/api/videos", _usuarioA);

            Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
            using var json = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
            Assert.Equal(JsonValueKind.Array, json.RootElement.ValueKind);
            Assert.Equal(2, json.RootElement.GetArrayLength());
            Assert.Equal(video2.UniqueCode, json.RootElement[0].GetProperty("uniqueCode").GetGuid());
            Assert.Equal(video1.UniqueCode, json.RootElement[1].GetProperty("uniqueCode").GetGuid());
        }

        [Fact]
        public async Task GetVideos_SemToken_Retorna401()
        {
            var resposta = await GetSemToken("/api/videos");

            Assert.Equal(HttpStatusCode.Unauthorized, resposta.StatusCode);
            _factory.Repositorio.Verify(r => r.ListarPorUsuarioAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Never);
        }

        [Fact]
        public async Task GetVideos_ListaVazia_Retorna200()
        {
            _factory.Repositorio.Setup(r => r.ListarPorUsuarioAsync(_usuarioA, It.IsAny<CancellationToken>()))
                .ReturnsAsync(new List<VideoEntity>());

            var resposta = await Get("/api/videos", _usuarioA);

            Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
            using var json = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
            Assert.Equal(0, json.RootElement.GetArrayLength());
        }

        [Fact]
        public async Task GetVideoPorUniqueCode_ComProprietario_Retorna200()
        {
            var uniqueCode = Guid.NewGuid();
            var video = CriarVideoConcluido(uniqueCode, _usuarioA);
            _factory.Repositorio.Setup(r => r.ObterParaConsultaPorUniqueCodesAsync(uniqueCode, _usuarioA, It.IsAny<CancellationToken>()))
                .ReturnsAsync(video);

            var resposta = await Get($"/api/videos/{uniqueCode}", _usuarioA);

            Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
            using var json = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
            Assert.Equal(uniqueCode, json.RootElement.GetProperty("uniqueCode").GetGuid());
            Assert.Equal("Concluido", json.RootElement.GetProperty("status").GetString());
        }

        [Fact]
        public async Task GetVideoPorUniqueCode_SemToken_Retorna401()
        {
            var resposta = await GetSemToken($"/api/videos/{Guid.NewGuid()}");

            Assert.Equal(HttpStatusCode.Unauthorized, resposta.StatusCode);
            _factory.Repositorio.Verify(r => r.ObterParaConsultaPorUniqueCodesAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Never);
        }

        [Fact]
        public async Task GetVideoPorUniqueCode_InexistenteOuOutroUsuario_Retorna404()
        {
            var uniqueCode = Guid.NewGuid();
            _factory.Repositorio.Setup(r => r.ObterParaConsultaPorUniqueCodesAsync(uniqueCode, It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync((VideoEntity?)null);

            var resposta = await Get($"/api/videos/{uniqueCode}", _usuarioA);

            Assert.Equal(HttpStatusCode.NotFound, resposta.StatusCode);
        }

        [Fact]
        public async Task GetVideoEndpoints_IsolamentoEntreUsuarios()
        {
            var videoUsuarioA = CriarVideoPendente(Guid.NewGuid(), _usuarioA);
            var videoUsuarioB = CriarVideoPendente(Guid.NewGuid(), _usuarioB);

            _factory.Repositorio.Setup(r => r.ListarPorUsuarioAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
                .Returns<Guid, CancellationToken>((usuario, _) =>
                    Task.FromResult<IReadOnlyList<VideoEntity>>(usuario == _usuarioA ? [videoUsuarioA] : [videoUsuarioB]));

            _factory.Repositorio.Setup(r => r.ObterParaConsultaPorUniqueCodesAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
                .Returns<Guid, Guid, CancellationToken>((video, usuario, _) =>
                {
                    if (video == videoUsuarioA.UniqueCode && usuario == _usuarioA) return Task.FromResult<VideoEntity?>(videoUsuarioA);
                    if (video == videoUsuarioB.UniqueCode && usuario == _usuarioB) return Task.FromResult<VideoEntity?>(videoUsuarioB);
                    return Task.FromResult<VideoEntity?>(null);
                });

            var listaA = await Get("/api/videos", _usuarioA);
            var listaB = await Get("/api/videos", _usuarioB);
            var detalheAcomB = await Get($"/api/videos/{videoUsuarioA.UniqueCode}", _usuarioB);

            Assert.Equal(HttpStatusCode.OK, listaA.StatusCode);
            Assert.Equal(HttpStatusCode.OK, listaB.StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, detalheAcomB.StatusCode);
        }

        private async Task<HttpResponseMessage> Get(string path, Guid usuario)
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, path);
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", ApiFactory.CriarToken(usuario.ToString()));
            return await _client.SendAsync(request);
        }

        private async Task<HttpResponseMessage> GetSemToken(string path)
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, path);
            return await _client.SendAsync(request);
        }

        private static VideoEntity CriarVideoPendente(Guid uniqueCode, Guid usuarioCode)
        {
            return VideoEntity.Criar(uniqueCode, usuarioCode, "video.mp4", "video/mp4", 1024, $"{usuarioCode:D}/{uniqueCode:D}.mp4");
        }

        private static VideoEntity CriarVideoConcluido(Guid uniqueCode, Guid usuarioCode)
        {
            var video = CriarVideoPendente(uniqueCode, usuarioCode);
            video.ConcluirProcessamento($"{usuarioCode:D}/{uniqueCode:D}.zip", 15, 4096, DateTime.UtcNow.AddMinutes(-1));
            return video;
        }
    }
}
