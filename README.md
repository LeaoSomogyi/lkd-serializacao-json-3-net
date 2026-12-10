# lkd-serializacao-json-3-net — Serialização JSON no ASP.NET Core 10 (System.Text.Json)

[![CI](https://github.com/LeaoSomogyi/lkd-serializacao-json-3-net/actions/workflows/ci.yml/badge.svg)](https://github.com/LeaoSomogyi/lkd-serializacao-json-3-net/actions/workflows/ci.yml)

![.NET 10](https://img.shields.io/badge/.NET-10-512BD4?logo=dotnet&logoColor=white)
![C# 14](https://img.shields.io/badge/C%23-14-239120?logo=csharp&logoColor=white)
![ASP.NET Core 10](https://img.shields.io/badge/ASP.NET%20Core-10%20MVC%20%2B%20Controllers-512BD4)
![System.Text.Json](https://img.shields.io/badge/System.Text.Json-10-512BD4)
![MongoDB 8](https://img.shields.io/badge/MongoDB-8-47A248?logo=mongodb&logoColor=white)
![k6](https://img.shields.io/badge/k6-load%20test-7D64FF?logo=k6&logoColor=white)
![License: MIT](https://img.shields.io/badge/License-MIT-yellow.svg)

Este repositório faz parte da série **"ASP.NET Core vs Spring Boot"** que publico no LinkedIn. A ideia **não** é eleger
um vencedor, e sim mostrar os pontos fortes de cada stack implementando **exatamente o mesmo contrato HTTP e o mesmo
comportamento** dos dois lados. Este é o **post #3: serialização JSON**.

Os dois serializadores nativos chegam ao **mesmo JSON**, com filosofias diferentes. O **Jackson 3** é um canivete suíço
guiado por **anotações e módulos** (views, mix-ins, polimorfismo, tudo declarativo), e o Spring Boot expõe boa parte disso
em **propriedades** do `application.yml`. O **System.Text.Json** (STJ) é **enxuto, rápido e seguro por padrão**: escapa
tudo que não é ASCII, escreve enum como número e ignora campo desconhecido. O que falta você liga em
`JsonSerializerOptions` ou escreve com **contract customization** (`IJsonTypeInfoResolver`). E o MVC faz
**streaming de `IAsyncEnumerable<T>`** sem uma linha a mais.

- Este repo (.NET 10): <https://github.com/LeaoSomogyi/lkd-serializacao-json-3-net>
- Repo irmão (Java 25 / Spring Boot 4.2 / Jackson 3): <https://github.com/LeaoSomogyi/lkd-serializacao-json-3-java>
- Repo central da série: <https://github.com/LeaoSomogyi/lkd-java-vs-net-posts>

---

## Sumário

1. [O que este repo demonstra](#1-o-que-este-repo-demonstra)
2. [Arquitetura](#2-arquitetura)
3. [Como rodar](#3-como-rodar)
4. [Tour pelo código](#4-tour-pelo-código)
5. [A configuração inteira do serializador](#5-a-configuração-inteira-do-serializador)
6. [Pegadinhas](#6-pegadinhas)
7. [Lado a lado com o Spring Boot](#7-lado-a-lado-com-o-spring-boot)
8. [O que mudou no System.Text.Json 9/10](#8-o-que-mudou-no-systemtextjson-910)
9. [Testes](#9-testes)
10. [Performance (k6)](#10-performance-k6)
11. [Estrutura de pastas](#11-estrutura-de-pastas)
12. [Licença](#12-licença)

---

## 1. O que este repo demonstra

Cinco peças, cada uma com um endpoint que deixa o comportamento do serializador **visível**:

1. **Defaults e configuração global**: o MESMO JSON do Java (acentos, enum como string, `null` omitido, datas, decimal
   com a escala, mapa, objeto aninhado) a partir de **um** extension method, `AddLkdJson()` —
   `GET /api/json/showcase`.
2. **Polimorfismo**: `[JsonPolymorphic]` + `[JsonDerivedType]` num `abstract record`, com o discriminador `type`
   aceito **fora de ordem** (`AllowOutOfOrderMetadataProperties`, .NET 9+) — `POST /api/json/shipping/quote`.
3. **Entrada estrita**: propriedade desconhecida (`UnmappedMemberHandling.Disallow`) e **propriedade duplicada**
   (`AllowDuplicateProperties = false`, **novo no .NET 10**) viram **400 "Invalid JSON"** com `reason`.
4. **JSON Views e mix-in, à mão**: o mesmo `ProductResponse` recortado em `GET /api/products/summary`
   (`id`, `name`, `price`) e o `supplier` do showcase renomeado/escondido sem tocar na classe "de terceiro" — tudo
   com **contract customization** (o Jackson tem isso pronto em anotações).
5. **Streaming de array JSON direto do cursor do Mongo, pronto**: a action devolve `IAsyncEnumerable<ProductResponse>`
   e o formatter escreve item a item — `GET /api/products/stream`.

Além disso (herdado dos posts #1 e #2): CRUD com **MVC + Repository** sobre o MongoDB (documento **idêntico** ao do
Spring Data), **ProblemDetails (RFC 9457)** com `correlationId` em toda resposta de erro, API key nas operações de
escrita, **Swagger/OpenAPI** nativo, **Central Package Management**, testes com `WebApplicationFactory<Program>` e k6.

## 2. Arquitetura

### Camadas

```mermaid
flowchart LR
    Client([Cliente HTTP])

    subgraph Pipeline["Pipeline ASP.NET Core"]
        direction LR
        EH[ExceptionHandler<br/>GlobalExceptionHandler]
        CID[CorrelationIdMiddleware]
        MVC[MVC<br/>SystemTextJson input/output formatters<br/>ApiKeyFilter · ProducesJsonView]
    end

    subgraph App["Aplicação"]
        PC[ProductsController]
        JC[JsonController]
        PS[ProductService]
        SS[ShowcaseService<br/>dados fixos]
        SH[ShippingService]
        IR[(IProductRepository)]
        MR[MongoProductRepository]
    end

    subgraph Json["Json/ (contrato)"]
        OPT[JsonConfiguration.Apply<br/>opções globais]
        VC[VendorInfoContract<br/>mix-in]
        VW[JsonViewModifier +<br/>JsonViewOptionsCache]
    end

    DB[(MongoDB<br/>lkd.products)]

    Client --> EH --> CID --> MVC --> PC & JC
    PC --> PS --> IR --> MR --> DB
    JC --> SS & SH
    MVC -. usa .-> OPT
    OPT -. modifier .-> VC
    VW -. parte do resolver de .-> OPT
```

### `GET /api/products/stream`: quem fecha o cursor

```mermaid
sequenceDiagram
    autonumber
    participant C as Cliente
    participant F as SystemTextJsonOutputFormatter
    participant A as ProductsController.Stream<br/>(async iterator)
    participant S as ProductService.StreamAsync
    participant R as MongoProductRepository.StreamAsync
    participant M as MongoDB

    C->>F: GET /api/products/stream?limit=50
    Note over F: a action devolveu IAsyncEnumerable<ProductResponse><br/>(nada executou ainda)
    F->>C: 200 + "[" (cabeçalhos enviados)
    F->>A: await foreach (MoveNextAsync)
    A->>S: await foreach
    S->>R: await foreach
    R->>M: find().sort({_id:1}).limit(50) (ToCursorAsync)
    loop a cada lote do cursor
        M-->>R: lote de documentos
        R-->>S: yield return Product
        S-->>A: yield return ProductResponse
        A-->>F: item
        F->>C: {"id":...}, (escrito e "flushado" aos poucos)
    end
    F->>C: "]"
    F->>A: DisposeAsync (fim, erro ou cliente caiu)
    A->>S: DisposeAsync
    S->>R: DisposeAsync
    R->>M: using var cursor → killCursors (se ainda aberto)
```

O `CancellationToken` é o `HttpContext.RequestAborted`: se o cliente cair, o `MoveNextAsync` do cursor é cancelado e o
`DisposeAsync` em cadeia fecha o cursor no servidor. No Java, o mesmo endpoint é escrito à mão com
`StreamingResponseBody` + `JsonGenerator` + `try-with-resources` no `Stream<Product>` do `MongoTemplate`.

## 3. Como rodar

**Pré-requisito: só Docker** (com Docker Compose v2). Não precisa ter o .NET SDK instalado para subir a aplicação.

```bash
docker compose up --build
```

- API: <http://localhost:8082>
- **Swagger UI: <http://localhost:8082/swagger>** (documento OpenAPI em <http://localhost:8082/openapi/v1.json>)
- MongoDB: `localhost:27017` (se a porta estiver ocupada, por exemplo pelo compose do repo Java, use
  `MONGO_PORT=27018 docker compose up --build`)
- API key padrão: `lkd-demo-key` (troque com `API_KEY=minha-chave docker compose up --build`)

> Sem Docker, com o .NET 10 SDK e um Mongo local: `dotnet run --project src/Lkd.SerializacaoJson.Api`
> (sobe em <http://localhost:8082> pelo `launchSettings.json`).

### Testando pelo Swagger

1. Abra <http://localhost:8082/swagger> e clique em **Authorize**.
2. Informe `lkd-demo-key` (header `X-Api-Key`), confirme em **Authorize** e feche a janela.
3. Em **POST /api/products**, clique em **Try it out** → **Execute**: o corpo de exemplo já vem preenchido (`201`).

### Exemplos com `curl`

```bash
BASE=http://localhost:8082
KEY=lkd-demo-key
CT='Content-Type: application/json'

curl -s $BASE/health
# {"status":"UP","stack":"aspnetcore-10"}

# --- Peça 1: o showcase (sem banco, determinístico) ------------------------------------------
curl -s $BASE/api/json/showcase | jq .
```

```json
{
  "id": "665f1c2e8a1b2c3d4e5f6a7b",
  "name": "Teclado mecânico",
  "sku": "KB-001",
  "price": 199.90,
  "availability": "LOW_STOCK",
  "createdAt": "2026-12-11T12:00:00.123Z",
  "releaseDate": "2026-12-11",
  "tags": ["periférico", "usb-c"],
  "dimensions": { "widthCm": 44.5, "heightCm": 3.8, "depthCm": 13.2 },
  "attributes": { "layout": "ABNT2", "switch": "brown" },
  "shipping": [
    { "type": "express", "days": 1, "fee": 29.90 },
    { "type": "pickup", "storeCode": "SP-01" }
  ],
  "supplier": { "name": "ACME Periféricos Ltda", "country": "BR" }
}
```

> O `jq` reformata números (`199.90` vira `199.9`). Para ver a escala real, use `curl -s` sem o `jq`.
> Repare no que **não** está aí: `discountPrice` (é `null`), `legalName` e `internalCode` (mix-in).

```bash
# --- Peça 2: polimorfismo ---------------------------------------------------------------------
curl -s -X POST $BASE/api/json/shipping/quote -H "$CT" -d '{"type":"express","days":1,"fee":29.90}'
# {"option":{"type":"express","days":1,"fee":29.90},"summary":"express: 1 dia(s), frete 29.90"}

curl -s -X POST $BASE/api/json/shipping/quote -H "$CT" -d '{"days":2,"fee":19.9,"type":"express"}'
# {"option":{"type":"express","days":2,"fee":19.9},"summary":"express: 2 dia(s), frete 19.90"}   <- "type" no fim: aceito

curl -s -X POST $BASE/api/json/shipping/quote -H "$CT" -d '{"type":"pickup","storeCode":"SP-01"}'
# {"option":{"type":"pickup","storeCode":"SP-01"},"summary":"pickup: loja SP-01"}

curl -s -X POST $BASE/api/json/shipping/quote -H "$CT" -d '{"type":"drone","days":1}'
# 400 {"type":"https://tools.ietf.org/html/rfc9110#section-15.5.1","title":"Invalid JSON","status":400,
#      "detail":"The request body is not valid JSON for this endpoint.","instance":"/api/json/shipping/quote",
#      "reason":"unknown-type","correlationId":"...", ...}

curl -s -X POST $BASE/api/json/shipping/quote -H "$CT" -d '{"days":1,"fee":9.90}'   # sem "type": 400 unknown-type (e não 500)

# --- CRUD + Peça 3: entrada estrita -----------------------------------------------------------
curl -i -X POST $BASE/api/products -H "$CT" -d '{"name":"Teclado","sku":"KB-001","price":199.90,"stock":10}'
# 401 "Missing X-Api-Key header."

curl -s -X POST $BASE/api/products -H "$CT" -H "X-Api-Key: $KEY" \
  -d '{"name":"Teclado","sku":"KB-001","price":199.90,"stock":10,"color":"preto"}'
# 400 ... "title":"Invalid JSON", "reason":"unknown-property", "property":"color"

curl -s -X POST $BASE/api/products -H "$CT" -H "X-Api-Key: $KEY" \
  -d '{"name":"Teclado","name":"Mouse","sku":"KB-001","price":199.90,"stock":10}'
# 400 ... "reason":"duplicate-property", "property":"name"

curl -s -X POST $BASE/api/products -H "$CT" -H "X-Api-Key: $KEY" -d '{"name":'
# 400 ... "reason":"malformed"

curl -s -X POST $BASE/api/products -H "$CT" -H "X-Api-Key: $KEY" -d '{"name":"","sku":"","price":0,"stock":-1}'
# 400 "One or more validation errors occurred." com "errors" (validação continua sendo validação)

curl -s -X POST $BASE/api/products -H "$CT" -H "X-Api-Key: $KEY" \
  -d '{"name":"Teclado","sku":"KB-001","price":199.90,"stock":10}'
# 201 {"id":"...","name":"Teclado","sku":"KB-001","price":199.90,"stock":10,"createdAt":"...Z"}

ID=$(curl -s $BASE/api/products | jq -r '.[0].id')
curl -s $BASE/api/products/$ID                       # "price":199.90 (escala preservada, ida e volta no Mongo)

# --- Peça 4: JSON View (à mão) ----------------------------------------------------------------
curl -s "$BASE/api/products/summary?limit=10"
# [{"id":"...","name":"Teclado","price":199.90}]

# --- Peça 5: streaming (pronto) ---------------------------------------------------------------
curl -sN "$BASE/api/products/stream?limit=50"
# [{"id":"...","name":"Teclado","sku":"KB-001","price":199.90,"stock":10,"createdAt":"..."}, ...]

curl -i -X DELETE $BASE/api/products/$ID -H "X-Api-Key: $KEY"   # 204
```

## 4. Tour pelo código

| Peça | Arquivo | O que faz |
|---|---|---|
| 1. Configuração global | [`JsonConfiguration.cs`](src/Lkd.SerializacaoJson.Api/Configuration/JsonConfiguration.cs) | `AddLkdJson()`: todas as opções do STJ, comentadas linha a linha |
| 1. Showcase | [`ShowcaseService.cs`](src/Lkd.SerializacaoJson.Api/Services/ShowcaseService.cs), [`ShowcaseResponse.cs`](src/Lkd.SerializacaoJson.Api/Dtos/ShowcaseResponse.cs), [`JsonController.cs`](src/Lkd.SerializacaoJson.Api/Controllers/JsonController.cs) | O objeto fixo e o `GET /api/json/showcase` |
| 2. Polimorfismo | [`ShippingOption.cs`](src/Lkd.SerializacaoJson.Api/Shipping/ShippingOption.cs), [`ShippingService.cs`](src/Lkd.SerializacaoJson.Api/Services/ShippingService.cs) | `[JsonPolymorphic]`/`[JsonDerivedType]` e o `switch` por tipo |
| 3. Classificação do erro | [`JsonErrorClassifier.cs`](src/Lkd.SerializacaoJson.Api/Json/JsonErrorClassifier.cs) | Mensagem do STJ → `reason` (+ `property`) |
| 3. Resposta 400 | [`InvalidJsonResponseFactory.cs`](src/Lkd.SerializacaoJson.Api/Web/InvalidJsonResponseFactory.cs) | `InvalidModelStateResponseFactory`: "Invalid JSON" ou o 400 de validação |
| 2/3. Sem discriminador | [`GlobalExceptionHandler.cs`](src/Lkd.SerializacaoJson.Api/Web/GlobalExceptionHandler.cs) | `NotSupportedException` do STJ → 400 `unknown-type` |
| 4. Views (atributo) | [`Views.cs`](src/Lkd.SerializacaoJson.Api/Json/Views.cs), [`JsonViewAttribute.cs`](src/Lkd.SerializacaoJson.Api/Json/JsonViewAttribute.cs), [`ProductResponse.cs`](src/Lkd.SerializacaoJson.Api/Dtos/ProductResponse.cs) | Marcadores `Summary`/`Detail` e `[property: JsonView(...)]` no record |
| 4. Views (modifier) | [`JsonViewModifier.cs`](src/Lkd.SerializacaoJson.Api/Json/JsonViewModifier.cs) | Esconde da saída o que está fora da view ativa |
| 4. Views (cache + filtro) | [`JsonViewOptionsCache.cs`](src/Lkd.SerializacaoJson.Api/Json/JsonViewOptionsCache.cs), [`ProducesJsonViewAttribute.cs`](src/Lkd.SerializacaoJson.Api/Json/ProducesJsonViewAttribute.cs) | Uma `JsonSerializerOptions` por view; troca `ObjectResult` por `JsonResult` |
| 4. Mix-in | [`VendorInfoContract.cs`](src/Lkd.SerializacaoJson.Api/Json/VendorInfoContract.cs), [`VendorInfo.cs`](src/Lkd.SerializacaoJson.Api/Vendor/VendorInfo.cs) | `LegalName` → `name`, some `InternalCode`, sem tocar na classe |
| 5. Streaming | [`ProductsController.cs`](src/Lkd.SerializacaoJson.Api/Controllers/ProductsController.cs), [`ProductService.cs`](src/Lkd.SerializacaoJson.Api/Services/ProductService.cs), [`MongoProductRepository.cs`](src/Lkd.SerializacaoJson.Api/Repositories/MongoProductRepository.cs) | `IAsyncEnumerable<T>` do cursor até a resposta |
| Correlation id | [`CorrelationIdMiddleware.cs`](src/Lkd.SerializacaoJson.Api/Web/CorrelationIdMiddleware.cs), [`ProblemDetailsCustomization.cs`](src/Lkd.SerializacaoJson.Api/Web/ProblemDetailsCustomization.cs) | Header em toda resposta + `correlationId` em todo ProblemDetails |
| API key | [`ApiKeyFilter.cs`](src/Lkd.SerializacaoJson.Api/Web/ApiKeyFilter.cs) | Só onde há `[RequireApiKey]`; comparação em tempo constante |
| OpenAPI | [`OpenApiExtensions.cs`](src/Lkd.SerializacaoJson.Api/Configuration/OpenApiExtensions.cs) | Transformers: info, esquema `ApiKey`, exemplos, só `application/json` |
| Testes | [`tests/Lkd.SerializacaoJson.Tests`](tests/Lkd.SerializacaoJson.Tests) | `WebApplicationFactory<Program>` + repository em memória |

## 5. A configuração inteira do serializador

Tudo num lugar só ([`JsonConfiguration.cs`](src/Lkd.SerializacaoJson.Api/Configuration/JsonConfiguration.cs)), chamado
no `Program.cs` como `builder.Services.AddControllers().AddLkdJson();`:

```csharp
public static JsonSerializerOptions Apply(JsonSerializerOptions options)
{
    options.DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull;                    // null omitido
    options.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.SnakeCaseUpper));   // LowStock -> "LOW_STOCK"
    options.Encoder = JavaScriptEncoder.Create(UnicodeRanges.All);                           // "mecânico", sem â
    options.UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow;                    // desconhecida -> erro
    options.AllowDuplicateProperties = false;                                                // duplicada -> erro (.NET 10)
    options.AllowOutOfOrderMetadataProperties = true;                                        // "type" em qualquer posição (.NET 9)
    options.TypeInfoResolver = (options.TypeInfoResolver ?? new DefaultJsonTypeInfoResolver())
        .WithAddedModifier(VendorInfoContract.Apply);                                        // "mix-in"
    return options;
}
```

| Comportamento | ASP.NET Core 10 (este repo) | Spring Boot 4 + Jackson 3 (repo Java) |
|---|---|---|
| camelCase | padrão (`JsonSerializerDefaults.Web`) | padrão (nomes Java já são camelCase) |
| `null` omitido | `DefaultIgnoreCondition = WhenWritingNull` | `spring.jackson.default-property-inclusion: non_null` |
| enum como `UPPER_SNAKE` | `JsonStringEnumConverter(JsonNamingPolicy.SnakeCaseUpper)` — **sem isso sai `1`** | padrão (nome da constante) |
| acentos sem escape | `Encoder = JavaScriptEncoder.Create(UnicodeRanges.All)` | padrão (UTF-8 cru) |
| datas | `DateTime` UTC → `...Z`; `DateOnly` → `"2026-12-11"` (nativos) | `Instant`/`LocalDate` ISO por padrão no Jackson 3 |
| decimal | `decimal` guarda a escala: `199.90` | `BigDecimal` guarda a escala: `199.90` |
| propriedade desconhecida | `UnmappedMemberHandling = Disallow` | `fail-on-unknown-properties: true` (o **Boot desliga** por padrão) |
| propriedade duplicada | `AllowDuplicateProperties = false` (.NET 10) | `StreamReadFeature.STRICT_DUPLICATE_DETECTION` |
| discriminador fora de ordem | `AllowOutOfOrderMetadataProperties = true` (.NET 9) | aceito por padrão |
| mix-in | modifier `WithAddedModifier(...)` | `@JacksonMixin` |
| views | atributo + modifier + filtro, à mão | `@JsonView` |
| nome de propriedade sem diferenciar maiúsculas | **ligado** no `Web` (`{"NAME":...}` é aceito) | desligado (`NAME` é desconhecida) |

As opções vão para **dois lugares**: as do MVC (`AddJsonOptions`, usadas pelos formatters dos controllers) e as "HTTP"
(`ConfigureHttpJsonOptions`, usadas pelo gerador de OpenAPI e pelo writer de ProblemDetails do `IExceptionHandler`).
Assim o documento OpenAPI mostra o enum como string e o `VendorInfo` com o mix-in.

**E o `JsonSerializerOptions.Strict` do .NET 10?** É um preset com `AllowDuplicateProperties = false`,
`UnmappedMemberHandling = Disallow`, `PropertyNameCaseInsensitive = false`, `RespectNullableAnnotations = true` e
`RespectRequiredConstructorParameters = true`. Não dá para usá-lo direto no MVC: é uma instância **congelada**
(`IsReadOnly`), e o MVC já tem a própria instância de opções, que só pode ser **alterada**. Então copiamos as duas
opções que interessam. `RespectNullableAnnotations` ficou de fora de propósito: com ela, `{"name": null}` viraria
"Invalid JSON" em vez do 400 de validação com `"name is required"`.

## 6. Pegadinhas

### 1. Acentos escapados por padrão

Sem configurar nada, `"Teclado mecânico"` sai `"Teclado mecânico"`: o encoder padrão do STJ escapa **tudo** fora do
ASCII básico. É JSON válido (qualquer parser lê igual), mas é ruim de ler e maior. `JavaScriptEncoder.Create(UnicodeRanges.All)`
libera os acentos e **continua** escapando `<`, `>`, `&`, `'` e `+` (caracteres sensíveis em HTML). Por que **não**
`JavaScriptEncoder.UnsafeRelaxedJsonEscaping`? Porque ele também deixa passar `<`, `>` e `&` sem escape: se esse JSON
for parar dentro de um `<script>` numa página, abre espaço para XSS. O nome "Unsafe" não é à toa.

### 2. Enum sai como número

`Availability.LowStock` sai `1` sem o `JsonStringEnumConverter`. Pior: se alguém reordenar o enum, o contrato muda em
silêncio. `JsonNamingPolicy.SnakeCaseUpper` (.NET 8+) faz o enum C# em PascalCase virar `LOW_STOCK`, igual à constante Java.

### 3. `JsonSerializerOptions.Strict` é congelado

Ver a [seção 5](#5-a-configuração-inteira-do-serializador). `options = JsonSerializerOptions.Strict` não existe no MVC, e
`JsonSerializerOptions.Strict.WriteIndented = true` lança `InvalidOperationException` (tem teste).

### 4. Erro de JSON chega como TEXTO no `ModelState`

O `SystemTextJsonInputFormatter` captura a `JsonException` e grava a **mensagem** no `ModelState`, sob a chave do caminho
JSON (`$.color`), e o MVC ainda acrescenta "The request field is required." para o parâmetro do corpo. Não há tipo de
exceção para "desconhecida" ou "duplicada": a classificação em `reason` é **por mensagem**
([`JsonErrorClassifier`](src/Lkd.SerializacaoJson.Api/Json/JsonErrorClassifier.cs)), com testes que geram as mensagens
com o próprio STJ. No Spring a exceção do Jackson tem tipo (`UnrecognizedPropertyException`, `InvalidTypeIdException`) e
chega na cadeia de causas da `HttpMessageNotReadableException`. A mensagem do STJ só chega ao `ModelState` porque
`JsonOptions.AllowInputFormatterExceptionMessages` é `true` por padrão.

### 5. Sem discriminador → `NotSupportedException` → 500

`{"days":1,"fee":9.90}` sem `type`: o STJ cai na base `ShippingOption`, que é **abstrata**, e lança
`NotSupportedException` ("Deserialization of interface or abstract types is not supported"). O input formatter só
converte `JsonException` em erro de `ModelState`; esta atravessa o model binding e viraria **500**. O
[`GlobalExceptionHandler`](src/Lkd.SerializacaoJson.Api/Web/GlobalExceptionHandler.cs) reconhece a exceção vinda do
`System.Text.Json` e devolve 400 `unknown-type` (tem teste).

### 6. Options por requisição matam o cache de metadados

O STJ guarda o contrato de cada tipo (montado por reflexão) **dentro** da instância de `JsonSerializerOptions`. Criar
`new JsonSerializerOptions(...)` a cada requisição (tentador num filtro de view) refaz essa reflexão sempre. O
[`JsonViewOptionsCache`](src/Lkd.SerializacaoJson.Api/Json/JsonViewOptionsCache.cs) cria **uma** por view e congela
(`MakeReadOnly`); o teste confere que duas requisições usam a **mesma** instância.

### 7. O modifier vale para o resolver inteiro

`WithAddedModifier` é chamado para **todo** tipo que o resolver monta: por isso o `if (typeInfo.Type != typeof(VendorInfo)) return;`.
E as opções das views partem do resolver do MVC (que já tem o mix-in): se partissem de um `DefaultJsonTypeInfoResolver`
novo, o `supplier` perderia o mix-in dentro de uma view. Nas views, a propriedade fora do recorte ganha
`ShouldSerialize = false` em vez de sair da lista: o `ProductResponse` é um record posicional, e o STJ casa cada
parâmetro do construtor com uma propriedade do contrato.

### 8. Propriedade chamada `Type` num subtipo polimórfico (.NET 10)

Se `ExpressShipping` tivesse uma propriedade `Type` (que vira `"type"`), ela colidiria com o discriminador. O .NET 10
passou a **validar** isso e lança `InvalidOperationException` no primeiro uso
([breaking change](https://learn.microsoft.com/dotnet/core/compatibility/serialization/10/property-name-validation)).
No Jackson, o equivalente é `include = As.EXISTING_PROPERTY`. Não reproduzimos no código; fica o aviso.

### 9. `PropertyNameCaseInsensitive = true` no `Web`

`{"NAME":"Teclado",...}` é **aceito** aqui (o `JsonSerializerDefaults.Web` liga a comparação sem diferenciar maiúsculas) e é
**propriedade desconhecida** (400) no Jackson. É uma diferença real entre as stacks e ficou **sem alinhar** de propósito
(tem teste documentando). O preset `Strict` desliga isso.

### 10. Streaming: erro depois do primeiro byte não vira ProblemDetails

Quando o formatter escreve o `[`, o `200` e os cabeçalhos já foram. Se o Mongo cair no meio, o cliente recebe um array
truncado (e a conexão é abortada), nunca um ProblemDetails. Igual no Java com `StreamingResponseBody`.

### 11. Lições dos posts #1 e #2 já aplicadas

OpenAPI com `OpenApiSecuritySchemeReference(..., context.Document)` (sem o documento, o JSON sai `"security": [{}]`),
números sem `["integer","string"]`, `[ProducesResponseType]` 201/204, só `application/json`, `Examples` em vez de
`Example`, modelos em `Microsoft.OpenApi` (2.x), e o iterador do cursor escrito à mão (evita a ambiguidade de
`ToListAsync`/`FirstOrDefaultAsync` entre o driver e o `System.Linq.AsyncEnumerable` do .NET 10). A diferença intencional
continua: POST **sem chave** e com **corpo inválido** dá **400** aqui e **401** no Spring (ordem dos filtros do MVC).

## 7. Lado a lado com o Spring Boot

| Conceito | ASP.NET Core 10 / System.Text.Json | Spring Boot 4 / Jackson 3 |
|---|---|---|
| Objeto central | `JsonSerializerOptions` | `JsonMapper` (imutável, via builder) |
| Configuração global | `AddJsonOptions(...)` / `ConfigureHttpJsonOptions(...)` | `spring.jackson.*` + `JsonMapperBuilderCustomizer` |
| Renomear propriedade | `[JsonPropertyName("x")]` | `@JsonProperty("x")` |
| Ignorar propriedade | `[JsonIgnore]` | `@JsonIgnore` |
| Omitir `null` | `JsonIgnoreCondition.WhenWritingNull` | `@JsonInclude(NON_NULL)` / `non_null` |
| Polimorfismo | `[JsonPolymorphic]` + `[JsonDerivedType]` | `@JsonTypeInfo` + `@JsonSubTypes` |
| Converter próprio | `JsonConverter<T>` | `ValueSerializer` / `ValueDeserializer` (ex-`JsonSerializer`/`JsonDeserializer`) |
| Registrar converter | `options.Converters.Add(...)` | `@JacksonComponent` |
| Mix-in | modifier de `IJsonTypeInfoResolver` (à mão) | `@JacksonMixin` |
| Views | à mão (atributo + modifier + filtro) | `@JsonView` |
| Streaming de array | `IAsyncEnumerable<T>` na action (pronto) | `StreamingResponseBody` + `JsonGenerator` (à mão) |
| Propriedade desconhecida | `UnmappedMemberHandling.Disallow` | `FAIL_ON_UNKNOWN_PROPERTIES` |
| Propriedade duplicada | `AllowDuplicateProperties = false` | `STRICT_DUPLICATE_DETECTION` |
| Erro de leitura | mensagem no `ModelState` → `InvalidModelStateResponseFactory` | `HttpMessageNotReadableException` → `@RestControllerAdvice` |
| Geração em tempo de compilação | **source generator** (`JsonSerializerContext`), sem reflexão, compatível com AOT | não há equivalente (Blackbird/Afterburner aceleram a reflexão, é outra coisa) |

### O que o .NET não tem pronto (e tudo bem)

- **JSON Views.** O STJ não tem `@JsonView`. Aqui são quatro peças pequenas: um atributo da aplicação
  (`[JsonView(typeof(Views.Summary))]`), um modifier que esconde o que está fora da view, um cache de
  `JsonSerializerOptions` por view e um filtro de resultado (`[ProducesJsonView]`) que troca o `ObjectResult` por um
  `JsonResult` com as opções da view. Umas 100 linhas, todas visíveis e depuráveis; em troca, o OpenAPI não sabe da
  view (o `/summary` aparece com o `ProductResponse` inteiro, enquanto o springdoc gera o schema recortado).
- **Mix-in.** Mudar o JSON de uma classe que não é sua é um modifier de 20 linhas
  ([`VendorInfoContract`](src/Lkd.SerializacaoJson.Api/Json/VendorInfoContract.cs)) em vez de uma classe abstrata
  anotada com `@JacksonMixin`. A contract customization (.NET 7+) é a porta de entrada para tudo isso.

> E o contrário: o Spring MVC **não** faz streaming de um array JSON a partir de um cursor sem código. O repo Java
> escreveu um `StreamingResponseBody` com `JsonGenerator` e `try-with-resources`; aqui é a assinatura da action
> (`IAsyncEnumerable<ProductResponse>`). Veja "O que o Spring não tem pronto (e tudo bem)" no
> [repo irmão](https://github.com/LeaoSomogyi/lkd-serializacao-json-3-java).

## 8. O que mudou no System.Text.Json 9/10

- **`AllowDuplicateProperties`** (.NET 10): rejeita `{"name":"a","name":"b"}` (antes: a última vencia, em silêncio).
  Vale para objetos, dicionários, `JsonDocument` e `JsonNode`.
- **`JsonSerializerOptions.Strict`** (.NET 10): preset "seguro" (duplicadas, desconhecidas, nullability, `required`).
  Ver [Harden your .NET JSON deserialization](https://duendesoftware.com/blog/20260430-harden-your-dotnet-json-deserialization).
- **Validação de nomes de metadados** (.NET 10): propriedade que colide com o discriminador lança
  `InvalidOperationException` ([nota](https://learn.microsoft.com/dotnet/core/compatibility/serialization/10/property-name-validation)).
- **`AllowOutOfOrderMetadataProperties`** (.NET 9): discriminador/metadados em qualquer posição do objeto.
- **`RespectNullableAnnotations`** e **`RespectRequiredConstructorParameters`** (.NET 9): `string` não anulável
  recebendo `null` vira erro. Não ligamos aqui (ver seção 5).
- **`JsonSerializerOptions.Web`** (.NET 9): a instância pronta do preset web (a que o ASP.NET Core usa como base).

## 9. Testes

Pré-requisito: .NET 10 SDK.

```bash
dotnet test
```

Os testes ficam em [`tests/Lkd.SerializacaoJson.Tests`](tests/Lkd.SerializacaoJson.Tests) e sobem a API **inteira**
com `WebApplicationFactory<Program>` (o `Program.cs` real, com `ValidateOnBuild` ligado). O que encosta no Mongo sai do
container e entra um repository em memória (que também implementa `StreamAsync`). Nenhum Mongo é necessário. Cobrem:

- **Peça 1:** showcase igual ao contrato (`JsonNode.DeepEquals`) e os trechos crus (`"Teclado mecânico"`, `LOW_STOCK`,
  sem `discountPrice`, sem `legalName`/`internalCode`, `{"type":"express"` primeiro, `199.90`); e, **sem MVC**, os
  padrões que o post cita: enum vira `1` sem o converter, acento vira `â` sem o encoder, `<` continua escapado;
- **Peça 2:** express, pickup, discriminador fora de ordem (e escrito primeiro na resposta), tipo desconhecido e tipo
  **ausente** (400, não 500);
- **Peça 3:** desconhecida (`property: "color"`), duplicada, JSON quebrado, tipo errado, PUT estrito, validação continua
  sendo validação, `{"NAME":...}` aceito; `JsonErrorClassifier` com mensagens **geradas pelo STJ**;
- **Peça 4:** `/summary` com exatamente `id`, `name`, `price`; o mesmo DTO completo sem view; rota `summary` não confundida
  com `{id}`; **mesma instância** de opções em duas requisições; mix-in com e sem o modifier;
- **Peça 5:** array completo, `limit` respeitado e ajustado (`0` → 1), ordem por id, mesmo conteúdo do `GET /api/products`;
- CRUD, API key, ProblemDetails com `correlationId`, escala do decimal no GET, a factory subindo **sem `IMongoClient`** e
  Swagger/OpenAPI.

> O build da imagem Docker **não** roda os testes. O CI roda `dotnet test` e depois sobe o compose e executa o
> [`scripts/smoke.sh`](scripts/smoke.sh) (idêntico ao do repo Java), que deixa um produto `KB-KEEP` gravado para o
> passo "Documento gravado no Mongo" mostrar o formato real.

## 10. Performance (k6)

O script [`perf/load.js`](perf/load.js) é **idêntico** nos repos Java e .NET (só muda o ambiente). O objetivo é medir o
**custo da serialização e desserialização por requisição**, não fazer benchmark definitivo:

1. **setup**: espera o `/health` (que também informa a stack) e cria 50 produtos (com API key);
2. **cenário** `constant-vus`: 50 VUs por 30 s fazendo, a cada iteração:
   - `GET /api/products/{id}` (objeto simples, com Mongo);
   - `GET /api/json/showcase` (objeto rico **sem banco**: enum, datas, mapa, polimorfismo, mix-in);
   - `POST /api/json/shipping/quote` (**desserialização polimórfica**, metade com o discriminador fora de ordem);
   - `GET /api/products/stream?limit=50` (array de 50 objetos escrito em **streaming**);
3. **thresholds**: `p(95) < 250 ms` (`< 500 ms` no stream) e menos de 1% de erros;
4. **handleSummary**: grava `perf/results/summary-aspnetcore-10.json`.

```bash
# com a API já de pé (docker compose up --build), em outro terminal:
docker compose --profile perf run --rm k6
```

Como ler: **p(50)** é a experiência típica; **p(95)/p(99)** mostram a cauda (GC, pool de threads, I/O). `showcase` e
`quote` isolam o serializador (sem banco); `stream` mostra o custo por item de um array grande. Rode **duas vezes**: a
primeira inclui warmup (JIT, tiered compilation, pool de conexões). Entre rodadas, `docker compose down -v` (o
`stream?limit=50` conta com o banco só com os 50 produtos do setup). `cpus: "2"` e `mem_limit: 1g` são iguais nos dois
composes. O `textSummary` vem do jslib do k6, então o container precisa de internet.

### Resultados

Medido em 10/12/2026 num Apple M5 (10 núcleos, 16 GB), macOS 27.2.1, Docker 29.9.3 (VM com ~8 GB), ASP.NET Core 10.0.16, MongoDB 8.3.17, k6 2.4.0, notebook na tomada.

**Rodada fria e rodada quente** (uma medição de cada, no mesmo container, banco zerado antes da fria; latências em ms; `req/s` é por endpoint):

| Cenário | Endpoint | avg | p50 | p95 | p99 | req/s |
|---|---|---|---|---|---|---|
| Frio | `GET /api/products/{id}` | 1,54 | 1,10 | 3,10 | 7,98 | 9.165 |
| Frio | `GET /api/json/showcase` | 0,99 | 0,70 | 2,01 | 4,83 | 9.165 |
| Frio | `POST /api/json/shipping/quote` | 1,01 | 0,71 | 2,08 | 5,17 | 9.165 |
| Frio | `GET /api/products/stream` | 1,75 | 1,27 | 3,79 | 9,28 | 9.165 |
| Quente | `GET /api/products/{id}` | 1,37 | 1,16 | 2,38 | 5,07 | 10.278 |
| Quente | `GET /api/json/showcase` | 0,89 | 0,75 | 1,70 | 2,74 | 10.278 |
| Quente | `POST /api/json/shipping/quote` | 0,91 | 0,75 | 1,71 | 2,90 | 10.278 |
| Quente | `GET /api/products/stream` | 1,56 | 1,34 | 2,58 | 6,17 | 10.278 |

**Número usado no [artigo da série](https://github.com/LeaoSomogyi/lkd-java-vs-net-posts/tree/main/posts/03-serializacao-json)** (carga inteira, os 4 endpoints juntos): mediana de 4 rodadas, cada uma em container novo, depois de 1 de warmup descartada.

| req/s | p50 | p95 | p99 | req/s (mín–máx) | p99 (mín–máx) |
|---|---|---|---|---|---|
| 34.567 | 0,99 ms | 3,07 ms | 7,99 ms | 34.202–34.954 | 7,41–8,10 ms |

## 11. Estrutura de pastas

```text
lkd-serializacao-json-3-net/
├── Lkd.SerializacaoJson.sln
├── Directory.Build.props          # TFM, nullable, implicit usings, metadados
├── Directory.Packages.props       # Central Package Management
├── Dockerfile                     # multi-stage: sdk:10.0 -> aspnet:10.0, usuário não-root
├── docker-compose.yml             # mongo + app (+ k6 no profile "perf")
├── perf/
│   ├── load.js                    # k6 (idêntico ao do repo Java)
│   └── results/                   # summary-<stack>.json (gerado)
├── scripts/
│   └── smoke.sh                   # smoke test do contrato (idêntico ao do repo Java)
├── src/
│   └── Lkd.SerializacaoJson.Api/
│       ├── Program.cs             # AddControllers().AddLkdJson() + pipeline
│       ├── Configuration/         # JsonConfiguration (peça 1), Mongo, OpenAPI, AppOptions
│       ├── Controllers/           # Products (CRUD + summary + stream), Json (showcase + quote), Health
│       ├── Domain/                # Product, ProductNotFoundException
│       ├── Dtos/                  # ProductResponse (com views), ShowcaseResponse, QuoteResponse...
│       ├── Json/                  # views, modifiers (view e mix-in), cache por view, classificador de erro
│       ├── Repositories/          # IProductRepository (com StreamAsync) + Mongo
│       ├── Services/              # ProductService, ShowcaseService, ShippingService
│       ├── Shipping/              # ShippingOption polimórfico (express | pickup)
│       ├── Vendor/                # VendorInfo, a classe "de terceiro" sem atributos
│       └── Web/                   # ApiKeyFilter, CorrelationId, GlobalExceptionHandler, Invalid JSON
└── tests/
    └── Lkd.SerializacaoJson.Tests/
        ├── Infrastructure/        # ApiFactory, repository em memória, relógio fixo, helpers
        ├── ShowcaseTests.cs, SerializerDefaultsTests.cs        # peça 1 (+ mix-in e views sem MVC)
        ├── ShippingQuoteTests.cs                               # peça 2
        ├── StrictInputTests.cs, JsonErrorClassifierTests.cs    # peça 3
        ├── JsonViewTests.cs                                    # peça 4
        ├── StreamTests.cs                                      # peça 5
        └── ProductsTests.cs, OpenApiTests.cs, MongoNotRequiredTests.cs
```

## 12. Licença

Distribuído sob a licença [MIT](LICENSE). © 2026 Leão Somogyi.
