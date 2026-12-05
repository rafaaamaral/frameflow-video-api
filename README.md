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

## Comunicação assíncrona (H09)

Após o upload ser armazenado (S3) e persistido (PostgreSQL), a API publica o evento `ProcessamentoVideoSolicitado` no RabbitMQ. O processamento em si (consumer) não faz parte desta etapa.

```
POST /api/videos -> valida -> S3 -> PostgreSQL (Pendente) -> RabbitMQ (frameflow.events) -> 201
```

- `IEventPublisher` (Application) é implementado por `RabbitMqEventPublisher` (Infrastructure), registrado como singleton.
- Uma única conexão e um único canal são reutilizados durante o ciclo de vida da aplicação; o acesso ao canal é serializado para suportar uploads concorrentes. Conexão e topologia têm recuperação automática, e conexão e canal são descartados no encerramento.

### Configuração do RabbitMQ

Seção `RabbitMq` (os valores padrão estão em `appsettings.json`, sem credenciais):

| Chave | Valor padrão |
|---|---|
| `HostName` | `localhost` |
| `Port` | `5672` |
| `VirtualHost` | `frameflow` |
| `UserName` / `Password` | **sem padrão**, defina externamente |
| `Exchange` | `frameflow.events` |
| `Queue` | `frameflow.video.processing` |
| `RoutingKey` | `video.processamento.solicitado` |
| `TimeoutSeconds` | `10` |

User Secrets:

```powershell
dotnet user-secrets set "RabbitMq:UserName" "<usuario>" --project src/FrameFlow.Video.Api
dotnet user-secrets set "RabbitMq:Password" "<senha>" --project src/FrameFlow.Video.Api
```

Variáveis de ambiente:

```powershell
$env:RabbitMq__UserName = "<usuario>"
$env:RabbitMq__Password = "<senha>"
```

O virtual host `frameflow` precisa existir e o usuário precisa ter permissão nele. Não versione credenciais.

### Topologia

| Item | Valor |
|---|---|
| Virtual host | `frameflow` |
| Exchange | `frameflow.events` (`topic`, durável) |
| Routing key | `video.processamento.solicitado` |
| Queue | `frameflow.video.processing` (durável) |
| Binding | queue -> exchange com a routing key acima |

Exchange, queue e binding são declarados pela API ao criar o canal.

### Contrato do evento

```json
{
  "eventId": "0b9f6c5e-1d7a-4c3e-9a55-6f2d8e1a7b10",
  "eventVersion": 1,
  "videoUniqueCode": "3f2b8c1e-6a4d-4c0e-9d57-1b2a3c4d5e6f",
  "usuarioUniqueCode": "9c1d2e3f-4a5b-4c6d-8e7f-0a1b2c3d4e5f",
  "storageKey": "<usuarioUniqueCode>/<videoUniqueCode>.mp4",
  "nomeOriginal": "video.mp4",
  "dataOcorrencia": "2025-01-01T12:00:00Z"
}
```

JSON em camelCase, `ContentType` `application/json`, `MessageId` igual ao `eventId` e `dataOcorrencia` em UTC.

### Publisher confirms e persistência

- Publisher confirms habilitados: a publicação só é considerada bem-sucedida após a confirmação do broker.
- `mandatory=true`: mensagem não roteada para nenhuma queue é tratada como falha.
- Confirmação negativa (nack), timeout e broker indisponível também são falhas de publicação.
- Mensagens são persistentes (`delivery_mode=2`) e a exchange e a queue são duráveis.

### Validação pelo RabbitMQ Management

1. Acesse o Management (por padrão `http://localhost:15672`) e entre com um usuário com acesso ao vhost `frameflow`.
2. Em *Exchanges*, confirme `frameflow.events` (tipo `topic`, durável) e o binding para `frameflow.video.processing`.
3. Faça um upload e verifique em *Queues* > `frameflow.video.processing` o aumento de *Ready*.
4. Use *Get messages* (com *Nack message requeue true*) para inspecionar o corpo, `message_id`, `content_type` e `delivery_mode`.

### Comportamento em caso de indisponibilidade

Se a publicação falhar após o armazenamento e a persistência:

- O erro é registrado em log com `EventId` e `VideoUniqueCode`.
- O arquivo no S3 e o registro no banco são **preservados**; o status continua `Pendente`. Não há compensação de exclusão.
- A API responde `503` com `ProblemDetails` e mensagem genérica, sem detalhes internos.
- Quando o broker volta, a conexão é recuperada automaticamente e os próximos uploads voltam a publicar.

### Limitações

- **Publicação direta, sem Outbox:** não há atomicidade entre o banco e o broker. Um vídeo `Pendente` cujo evento falhou não é republicado automaticamente; é necessário reprocessamento manual ou a futura implementação de Outbox.
- **Risco de duplicidade:** como o `503` ocorre depois da persistência, uma nova tentativa do cliente cria **outro** vídeo e outro evento (novos `videoUniqueCode` e `eventId`). Um evento também pode ser entregue mais de uma vez; os consumers futuros devem ser idempotentes (por exemplo, pelo `eventId`).
- Consumers, Outbox e Inbox ainda não existem.

## Testes

```powershell
dotnet test
dotnet test --collect:"XPlat Code Coverage" --results-directory ./TestResults
```

Os testes de integração usam `WebApplicationFactory` com repositório e storage mockados, sem PostgreSQL nem SeaweedFS. Eles definem por variáveis de ambiente um segredo JWT de teste e um limite de upload de 2 KiB.
