using Lkd.SerializacaoJson.Api.Configuration;
using Lkd.SerializacaoJson.Api.Repositories;
using Lkd.SerializacaoJson.Api.Services;
using Lkd.SerializacaoJson.Api.Web;
using Microsoft.AspNetCore.Mvc.ModelBinding.Metadata;

var builder = WebApplication.CreateBuilder(args);

// O container valida o grafo no startup em todos os ambientes (lição do post #2).
builder.Host.UseDefaultServiceProvider(options =>
{
    options.ValidateScopes = true;
    options.ValidateOnBuild = true;
});

// Logging: IncludeScopes = true faz o "CorrelationId:..." aberto pelo CorrelationIdMiddleware
// (logger.BeginScope) aparecer em TODA linha de log da requisição — o equivalente do %X{...} do MDC.
builder.Logging.AddSimpleConsole(options =>
{
    options.IncludeScopes = true;
    options.SingleLine = true;
    options.UseUtcTimestamp = true;
    options.TimestampFormat = "yyyy-MM-dd'T'HH:mm:ss.fff'Z' ";
});

builder.Services
    .AddControllers(options =>
    {
        // Filtro GLOBAL do MVC; só cobra a chave onde houver [RequireApiKey] (igual aos posts #1 e #2).
        options.Filters.AddService<ApiKeyFilter>();

        // Erros de validação com o nome JSON da propriedade ("name") e não o C# ("Name").
        options.ModelMetadataDetailsProviders.Add(new SystemTextJsonValidationMetadataProvider());
    })
    // Peças 1 a 4: TODA a configuração do System.Text.Json (ver Configuration/JsonConfiguration.cs).
    .AddLkdJson()
    // Peça 3: corpo que não é JSON válido para o endpoint -> 400 "Invalid JSON" com "reason".
    .ConfigureApiBehaviorOptions(options =>
        options.InvalidModelStateResponseFactory = InvalidJsonResponseFactory.Create);
builder.Services.AddScoped<ApiKeyFilter>();

// ProblemDetails (RFC 9457) para tudo: exceções, 401 e 400.
builder.Services.AddProblemDetails(options => options.CustomizeProblemDetails = ProblemDetailsCustomization.Apply);
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();

builder.Services.Configure<AppOptions>(builder.Configuration.GetSection(AppOptions.SectionName));

// OpenAPI nativo (Microsoft.AspNetCore.OpenApi): título, esquema ApiKey e exemplos via transformers.
builder.Services.AddLkdOpenApi();

builder.Services.AddMongo(builder.Configuration);                         // IMongoClient / IMongoDatabase (singleton)
builder.Services.AddScoped<IProductRepository, MongoProductRepository>();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddScoped<IProductService, ProductService>();
builder.Services.AddScoped<ShowcaseService>();
builder.Services.AddScoped<ShippingService>();

var app = builder.Build();

// PIPELINE: a ordem de registro é a ordem de execução (tema do post #1).
app.UseExceptionHandler();
app.UseMiddleware<CorrelationIdMiddleware>();

// Swagger UI em /swagger (só arquivos estáticos). Habilitado sempre: é um projeto de estudo.
app.UseSwaggerUI(options =>
{
    options.SwaggerEndpoint("/openapi/v1.json", "v1");
    options.RoutePrefix = "swagger";
});

app.UseRouting();
app.MapControllers();

// Documento OpenAPI em /openapi/v1.json (endpoint de infraestrutura, não é Minimal API de negócio).
app.MapOpenApi();

app.Run();

/// <summary>
/// Expõe a classe Program (gerada pelos top-level statements) para o
/// <c>WebApplicationFactory&lt;Program&gt;</c> dos testes de integração.
/// </summary>
public partial class Program
{
}
