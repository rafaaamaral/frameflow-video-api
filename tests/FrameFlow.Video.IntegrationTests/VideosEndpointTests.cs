using FrameFlow.Video.Application.Exceptions;
using FrameFlow.Video.Application.Interfaces.Services;
using Moq;
using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using VideoEntity = FrameFlow.Video.Domain.Aggregates.Videos.Video;

namespace FrameFlow.Video.IntegrationTests
{
    public class VideosEndpointTests : IClassFixture<ApiFactory>
    {
        private readonly ApiFactory _factory;
        private readonly HttpClient _client;
        private readonly Guid _usuario = Guid.NewGuid();

        public VideosEndpointTests(ApiFactory factory)
        {
            _factory = factory;
            _factory.Reiniciar();
            _client = factory.CreateClient();
        }

        private static byte[] Mp4(int tamanho = 64)
        {
            var dados = new byte[tamanho];
            Encoding.ASCII.GetBytes("ftyp").CopyTo(dados, 4);
            Encoding.ASCII.GetBytes("isom").CopyTo(dados, 8);
            return dados;
        }

        private HttpRequestMessage Requisicao(byte[]? arquivo, string nome = "video.mp4", string contentType = "video/mp4", string? token = null, string campo = "file")
        {
            var form = new MultipartFormDataContent();
            if (arquivo is not null)
            {
                var conteudo = new ByteArrayContent(arquivo);
                conteudo.Headers.ContentType = MediaTypeHeaderValue.Parse(contentType);
                form.Add(conteudo, campo, nome);
            }
            else
            {
                form.Add(new StringContent("x"), "outro");
            }

            var request = new HttpRequestMessage(HttpMethod.Post, "/api/videos") { Content = form };
            token ??= ApiFactory.CriarToken(_usuario.ToString());
            if (token.Length > 0)
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            return request;
        }

        private async Task<HttpResponseMessage> Enviar(HttpRequestMessage request)
        {
            using (request)
                return await _client.SendAsync(request);
        }

        private void NenhumEfeitoColateral()
        {
            _factory.Storage.Verify(s => s.EnviarAsync(It.IsAny<string>(), It.IsAny<Stream>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
            _factory.Repositorio.Verify(r => r.AdicionarAsync(It.IsAny<VideoEntity>(), It.IsAny<CancellationToken>()), Times.Never);
        }

        [Fact]
        public async Task Upload_Valido_Retorna201SemInformacoesInternas()
        {
            string? chave = null;
            _factory.Storage.Setup(s => s.EnviarAsync(It.IsAny<string>(), It.IsAny<Stream>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
                .Callback<string, Stream, string, CancellationToken>((k, _, _, _) => chave = k);

            var resposta = await Enviar(Requisicao(Mp4()));
            var corpo = await resposta.Content.ReadAsStringAsync();

            Assert.Equal(HttpStatusCode.Created, resposta.StatusCode);
            using var json = JsonDocument.Parse(corpo);
            var raiz = json.RootElement;
            Assert.True(Guid.TryParse(raiz.GetProperty("uniqueCode").GetString(), out _));
            Assert.Equal("video.mp4", raiz.GetProperty("nomeOriginal").GetString());
            Assert.Equal("video/mp4", raiz.GetProperty("contentType").GetString());
            Assert.Equal(64, raiz.GetProperty("tamanhoBytes").GetInt64());
            Assert.Equal("Pendente", raiz.GetProperty("status").GetString());
            Assert.True(raiz.TryGetProperty("dataCriacao", out _));

            var propriedades = raiz.EnumerateObject().Select(p => p.Name).Order().ToArray();
            Assert.Equal(new[] { "contentType", "dataCriacao", "nomeOriginal", "status", "tamanhoBytes", "uniqueCode" }, propriedades);

            Assert.NotNull(chave);
            Assert.DoesNotContain(chave!, corpo);
            Assert.DoesNotContain("videos-original", corpo);
            Assert.DoesNotContain(_usuario.ToString(), corpo);
            Assert.StartsWith($"{_usuario}/", chave);

            _factory.Repositorio.Verify(r => r.AdicionarAsync(
                It.Is<VideoEntity>(v => v.UsuarioUniqueCode == _usuario), It.IsAny<CancellationToken>()), Times.Once);
        }

        [Fact]
        public async Task Upload_SemToken_Retorna401()
        {
            var resposta = await Enviar(Requisicao(Mp4(), token: ""));

            Assert.Equal(HttpStatusCode.Unauthorized, resposta.StatusCode);
            NenhumEfeitoColateral();
        }

        [Fact]
        public async Task Upload_TokenMalformado_Retorna401()
        {
            var resposta = await Enviar(Requisicao(Mp4(), token: "isto.nao.eh-um-jwt"));

            Assert.Equal(HttpStatusCode.Unauthorized, resposta.StatusCode);
            NenhumEfeitoColateral();
        }

        [Fact]
        public async Task Upload_TokenAssinadoComOutraChave_Retorna401()
        {
            var token = ApiFactory.CriarToken(_usuario.ToString(), secret: "outra-chave-secreta-com-32-bytes-ou-mais!!");

            var resposta = await Enviar(Requisicao(Mp4(), token: token));

            Assert.Equal(HttpStatusCode.Unauthorized, resposta.StatusCode);
            NenhumEfeitoColateral();
        }

        [Fact]
        public async Task Upload_TokenExpirado_Retorna401()
        {
            var token = ApiFactory.CriarToken(_usuario.ToString(), expira: DateTime.UtcNow.AddMinutes(-5));

            var resposta = await Enviar(Requisicao(Mp4(), token: token));

            Assert.Equal(HttpStatusCode.Unauthorized, resposta.StatusCode);
            NenhumEfeitoColateral();
        }

        [Fact]
        public async Task Upload_TokenComIssuerOuAudienceInvalidos_Retorna401()
        {
            var issuerInvalido = ApiFactory.CriarToken(_usuario.ToString(), issuer: "Outro");
            var audienceInvalida = ApiFactory.CriarToken(_usuario.ToString(), audience: "Outra");

            Assert.Equal(HttpStatusCode.Unauthorized, (await Enviar(Requisicao(Mp4(), token: issuerInvalido))).StatusCode);
            Assert.Equal(HttpStatusCode.Unauthorized, (await Enviar(Requisicao(Mp4(), token: audienceInvalida))).StatusCode);
            NenhumEfeitoColateral();
        }

        [Theory]
        [InlineData(null)]
        [InlineData("nao-eh-guid")]
        [InlineData("00000000-0000-0000-0000-000000000000")]
        public async Task Upload_TokenComSubInvalido_Retorna401(string? sub)
        {
            var token = ApiFactory.CriarToken(sub);

            var resposta = await Enviar(Requisicao(Mp4(), token: token));

            Assert.Equal(HttpStatusCode.Unauthorized, resposta.StatusCode);
            NenhumEfeitoColateral();
        }

        [Fact]
        public async Task Upload_SemArquivo_Retorna400()
        {
            var resposta = await Enviar(Requisicao(null));

            Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
            NenhumEfeitoColateral();
        }

        [Fact]
        public async Task Upload_ArquivoVazio_Retorna400()
        {
            var resposta = await Enviar(Requisicao([]));

            Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
            NenhumEfeitoColateral();
        }

        [Fact]
        public async Task Upload_ArquivoAcimaDoLimite_Retorna413()
        {
            var resposta = await Enviar(Requisicao(Mp4((int)ApiFactory.LimiteBytes + 1)));

            Assert.Equal(HttpStatusCode.RequestEntityTooLarge, resposta.StatusCode);
            NenhumEfeitoColateral();
        }

        [Theory]
        [InlineData("video.exe", "application/octet-stream")]
        [InlineData("video.txt", "text/plain")]
        [InlineData("video.mp4", "text/plain")]
        public async Task Upload_FormatoNaoSuportado_Retorna415(string nome, string contentType)
        {
            var resposta = await Enviar(Requisicao(Mp4(), nome, contentType));

            Assert.Equal(HttpStatusCode.UnsupportedMediaType, resposta.StatusCode);
            NenhumEfeitoColateral();
        }

        [Fact]
        public async Task Upload_NaoMultipart_Retorna415()
        {
            var request = new HttpRequestMessage(HttpMethod.Post, "/api/videos")
            {
                Content = new StringContent("{}", Encoding.UTF8, "application/json")
            };
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", ApiFactory.CriarToken(_usuario.ToString()));

            var resposta = await Enviar(request);

            Assert.Equal(HttpStatusCode.UnsupportedMediaType, resposta.StatusCode);
        }

        [Fact]
        public async Task Upload_AssinaturaBinariaInvalida_Retorna400()
        {
            var resposta = await Enviar(Requisicao(Encoding.ASCII.GetBytes("isto nao e um video mp4 de verdade")));

            Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
            NenhumEfeitoColateral();
        }

        [Fact]
        public async Task Upload_StorageIndisponivel_Retorna503SemDetalhesInternos()
        {
            _factory.Storage.Setup(s => s.EnviarAsync(It.IsAny<string>(), It.IsAny<Stream>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
                .ThrowsAsync(new ArmazenamentoException("falha interna secreta", new HttpRequestException("http://seaweed:8333 recusou")));

            var resposta = await Enviar(Requisicao(Mp4()));
            var corpo = await resposta.Content.ReadAsStringAsync();

            Assert.Equal(HttpStatusCode.ServiceUnavailable, resposta.StatusCode);
            Assert.DoesNotContain("secreta", corpo);
            Assert.DoesNotContain("seaweed", corpo);
            _factory.Repositorio.Verify(r => r.AdicionarAsync(It.IsAny<VideoEntity>(), It.IsAny<CancellationToken>()), Times.Never);
        }

        [Fact]
        public async Task Upload_StorageComErroDeConfiguracao_Retorna500()
        {
            _factory.Storage.Setup(s => s.EnviarAsync(It.IsAny<string>(), It.IsAny<Stream>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
                .ThrowsAsync(new ArmazenamentoException("acesso negado", new InvalidOperationException()));

            var resposta = await Enviar(Requisicao(Mp4()));

            Assert.Equal(HttpStatusCode.InternalServerError, resposta.StatusCode);
        }

        [Fact]
        public async Task Upload_FalhaInesperadaNaPersistencia_Retorna500ECompensa()
        {
            _factory.Repositorio.Setup(r => r.AdicionarAsync(It.IsAny<VideoEntity>(), It.IsAny<CancellationToken>()))
                .ThrowsAsync(new InvalidOperationException("detalhe interno do banco"));

            var resposta = await Enviar(Requisicao(Mp4()));
            var corpo = await resposta.Content.ReadAsStringAsync();

            Assert.Equal(HttpStatusCode.InternalServerError, resposta.StatusCode);
            Assert.DoesNotContain("detalhe interno", corpo);
            _factory.Storage.Verify(s => s.ExcluirAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Once);
        }

        [Fact]
        public async Task Health_EhPublico_Retorna200()
        {
            var resposta = await _client.GetAsync("/health");

            Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        }
    }
}
