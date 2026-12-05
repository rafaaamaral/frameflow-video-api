# FrameFlow Video API

Serviço do FrameFlow responsável pelo **upload de vídeos** (história H08). Recebe o vídeo autenticado, valida o arquivo, armazena o objeto no bucket `videos-original` (SeaweedFS local ou AWS S3) e registra os metadados no PostgreSQL (`frameflow_video`) com status `Pendente`.

> Fora do escopo desta história: processamento (FFmpeg), mensageria, consulta de status e download.

## Arquitetura

Arquitetura Hexagonal e DDD, com os mesmos padrões do FrameFlow.Auth. Services são casos de uso, sem CQRS, MediatR ou AutoMapper.

```
src/
  FrameFlow.Video.Domain          Agregado Video, StatusVideo, DomainException (sem dependências de infraestrutura)
  FrameFlow.Video.Application     VideoService (caso de uso), DTOs, validação de arquivo, exceções,
                                  portas: IVideoRepository, IStorageService, IUsuarioLogadoService
  FrameFlow.Video.Infrastructure  EF Core/Npgsql (AppDbContext, VideoConfiguration, VideoRepository),
                                  S3StorageService (AWSSDK.S3), UsuarioLogadoService
  FrameFlow.Video.Api             VideosController, JWT, GlobalExceptionHandler, Swagger, /health
tests/
  FrameFlow.Video.UnitTests         Domain e Application (xUnit + Moq)
  FrameFlow.Video.IntegrationTests  WebApplicationFactory com PostgreSQL e S3 mockados
```

Tecnologias: .NET 10, ASP.NET Core, EF Core 10 + Npgsql, AWSSDK.S3, JWT Bearer (HS256), Swashbuckle, xUnit e Moq.

## Pré-requisitos

- .NET SDK 10
- PostgreSQL com o banco `frameflow_video`
- SeaweedFS com S3 habilitado em `http://localhost:8333` e o bucket `videos-original` já criado (a aplicação **não** cria buckets)
- Ferramenta `dotnet-ef`: `dotnet tool install --global dotnet-ef`
- Segredo JWT **idêntico** ao do FrameFlow.Auth

## Configuração

Segredos não são versionados. Use User Secrets em desenvolvimento e variáveis de ambiente nos demais ambientes.

```powershell
cd src/FrameFlow.Video.Api
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Host=localhost;Port=5432;Database=frameflow_video;Username=<usuario>;Password=<senha>"
dotnet user-secrets set "Jwt:SecretKey" "<mesma-chave-do-FrameFlow.Auth>"
dotnet user-secrets set "Storage:AccessKey" "<access-key-do-seaweedfs>"
dotnet user-secrets set "Storage:SecretKey" "<secret-key-do-seaweedfs>"
```

| Chave | Descrição | Padrão |
|---|---|---|
| `ConnectionStrings:DefaultConnection` | Conexão PostgreSQL | obrigatória |
| `Jwt:Issuer` | Emissor esperado | `FrameFlow.Auth` |
| `Jwt:Audience` | Audiência esperada | `FrameFlow` |
| `Jwt:SecretKey` | Chave HS256 compartilhada, mínimo 32 bytes, sem fallback | obrigatória |
| `Upload:MaxFileSizeBytes` | Tamanho máximo do arquivo | `104857600` (100 MiB) |
| `Storage:ServiceUrl` | Endpoint S3 customizado (somente SeaweedFS/local) | `http://localhost:8333` em Development |
| `Storage:Region` | Região | `us-east-1` |
| `Storage:ForcePathStyle` | Path-style addressing | `true` em Development |
| `Storage:OriginalBucket` | Bucket dos vídeos originais | `videos-original` |
| `Storage:AccessKey` / `Storage:SecretKey` | Credenciais estáticas (opcionais) | vazio |
| `Storage:TimeoutSegundos` | Timeout das operações no storage | `60` |
| `Storage:MaxTentativas` | Retentativas do SDK | `2` |

Variáveis de ambiente usam `__` como separador, por exemplo `Jwt__SecretKey`, `ConnectionStrings__DefaultConnection` e `Storage__ServiceUrl`.

**Produção (AWS S3):** não defina `Storage:ServiceUrl` nem as credenciais estáticas. O SDK usa a cadeia padrão de credenciais da AWS (IAM Role, variáveis de ambiente, etc.). Configure apenas `Storage:Region` e `Storage:OriginalBucket`.

## Migrations

As migrations **não** são aplicadas automaticamente na inicialização. A connection string precisa estar disponível (User Secrets ou variável de ambiente).

```powershell
# criar
dotnet ef migrations add <Nome> --project src/FrameFlow.Video.Infrastructure --startup-project src/FrameFlow.Video.Api --output-dir Persistence/Migrations

# aplicar
dotnet ef database update --project src/FrameFlow.Video.Infrastructure --startup-project src/FrameFlow.Video.Api
```

## Execução local

```powershell
dotnet restore
dotnet build
dotnet run --project src/FrameFlow.Video.Api --launch-profile https
```

- Swagger (somente Development): `https://localhost:7079/swagger`
- Health check público: `GET /health`

## Autenticação JWT

O serviço valida tokens emitidos pelo FrameFlow.Auth, sem consultá-lo a cada requisição:

- JWT Bearer com somente HS256 permitido.
- Validação de assinatura, emissor, audiência e expiração, com `ClockSkew = 0`.
- `MapInboundClaims = false`.
- A claim `sub` deve ser um GUID válido e não vazio. Ela identifica o proprietário do vídeo, que nunca é recebido no corpo da requisição.

No Swagger, use o botão **Authorize** e informe o token (sem o prefixo `Bearer`).

## Endpoint de upload

`POST /api/videos` (autenticado, `multipart/form-data`, campo `file`).

```bash
curl -X POST "https://localhost:7079/api/videos" \
  -H "Authorization: Bearer <token>" \
  -F "file=@./video.mp4;type=video/mp4"
```

Resposta `201 Created`:

```json
{
  "uniqueCode": "3f2b8c1e-6a4d-4c0e-9d57-1b2a3c4d5e6f",
  "nomeOriginal": "video.mp4",
  "contentType": "video/mp4",
  "tamanhoBytes": 1024,
  "status": "Pendente",
  "dataCriacao": "2025-01-01T12:00:00Z"
}
```

O `Id` interno, a `StorageKey` e URLs do armazenamento nunca são retornados.

### Formatos aceitos e limite

| Extensão | Content-Type aceito | Assinatura verificada |
|---|---|---|
| `.mp4` | `video/mp4` | `ftyp` no offset 4 |
| `.mov` | `video/quicktime` | átomo `ftyp`, `moov`, `mdat`, `wide`, `free` ou `skip` no offset 4 |
| `.avi` | `video/x-msvideo`, `video/avi`, `video/msvideo` | `RIFF` + `AVI ` |
| `.mkv` | `video/x-matroska`, `video/matroska` | cabeçalho EBML `1A 45 DF A3` |

- Tamanho máximo padrão de 100 MiB (`Upload:MaxFileSizeBytes`). Os limites de multipart e do Kestrel são derivados dele, com 1 MiB de overhead, e não são desabilitados.
- O nome original é sanitizado (sem caminhos e caracteres de controle ou inválidos, máximo de 255 caracteres).
- A chave no storage é `{usuarioUniqueCode}/{videoUniqueCode}.{extensao}`; o nome enviado pelo cliente nunca é usado. O objeto é privado.
- O arquivo é transmitido como stream, sem carregar tudo em memória.

### Respostas HTTP

| Status | Situação |
|---|---|
| 201 | Vídeo armazenado e registrado |
| 400 | Arquivo ausente, vazio ou com conteúdo incompatível com o formato declarado |
| 401 | Token ausente, inválido, expirado ou sem `sub` GUID válido |
| 413 | Arquivo acima do limite |
| 415 | Extensão ou Content-Type não suportado, ou requisição que não é `multipart/form-data` |
| 500 | Falha interna inesperada (inclui erros de configuração do storage, como acesso negado) |
| 503 | Storage indisponível (erros de rede, timeout, 5xx do S3) |

Erros usam `ProblemDetails` e não expõem stack traces, credenciais ou detalhes internos.

## Falhas entre armazenamento e banco de dados

Não há transação distribuída. A ordem é: validar, criar o agregado, **armazenar** e então **persistir**.

1. Se o armazenamento falhar, nada é persistido.
2. Se a persistência falhar após o armazenamento, a aplicação tenta excluir o objeto (compensação, com timeout próprio).
3. Se a compensação também falhar, a falha é registrada em log e a exceção original da persistência é relançada. Pode restar um objeto órfão no bucket, que deve ser tratado por rotina de limpeza ou política de lifecycle.

## Testes

```powershell
dotnet test
dotnet test --collect:"XPlat Code Coverage" --results-directory ./TestResults
```

Os testes de integração usam `WebApplicationFactory` com repositório e storage mockados, sem PostgreSQL nem SeaweedFS. Eles definem por variáveis de ambiente um segredo JWT de teste e um limite de upload de 2 KiB.
