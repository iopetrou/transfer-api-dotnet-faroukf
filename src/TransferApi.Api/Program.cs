using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.OpenApi;
using TransferApi.Api.Api;
using TransferApi.Api.Contracts;
using TransferApi.Api.Infrastructure.Persistence;
using TransferApi.Api.Services;

var builder = WebApplication.CreateBuilder(args);

// ---------------------------------------------------------------------------------------------
// Persistence
// ---------------------------------------------------------------------------------------------
// SQLite keeps the exercise self-contained: a real relational engine with real
// transactions and real locking, requiring nothing installed. EF Core's InMemory provider was the
// wrong choice here — it has no transactions and no constraints, so the concurrency and atomicity
// this API is built around could not be demonstrated, let alone tested.
var databasePath = builder.Configuration["Database:Path"]
                   ?? Path.Combine(builder.Environment.ContentRootPath, "App_Data", "bankdb.sqlite");

var databaseDirectory = Path.GetDirectoryName(Path.GetFullPath(databasePath));
if (!string.IsNullOrEmpty(databaseDirectory))
{
    Directory.CreateDirectory(databaseDirectory);
}

builder.Services.AddDbContext<BankDbContext>(options => options
    .UseSqlite($"Data Source={databasePath}")
    .AddInterceptors(new SqlitePragmaInterceptor()));

builder.Services.AddScoped<IUnitOfWork, EfUnitOfWork>();
builder.Services.AddScoped<IAccountRepository, AccountRepository>();
builder.Services.AddScoped<ITransactionRepository, TransactionRepository>();
builder.Services.AddScoped<IIdempotencyStore, IdempotencyStore>();
builder.Services.AddScoped<DatabaseInitializer>();

// ---------------------------------------------------------------------------------------------
// Application services
// ---------------------------------------------------------------------------------------------
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddScoped<ITransferService, TransferService>();

// ---------------------------------------------------------------------------------------------
// Web layer
// ---------------------------------------------------------------------------------------------
builder.Services
    .AddControllers()
    .AddJsonOptions(options =>
    {
        options.JsonSerializerOptions.PropertyNamingPolicy = System.Text.Json.JsonNamingPolicy.CamelCase;
        // Enums travel as upper-case names ("COMPLETED"), not ordinals: a client should never have
        // to know that 0 means completed, and reordering the enum must not change the contract.
        options.JsonSerializerOptions.Converters.Add(
            new JsonStringEnumConverter(UpperCaseJsonNamingPolicy.Instance, allowIntegerValues: false));
        options.JsonSerializerOptions.DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull;
    });

builder.Services.Configure<ApiBehaviorOptions>(options =>
{
    // Replace the framework's ValidationProblemDetails with this API's single error shape, so a
    // validation 400 and a business-rule 422 are parsed the same way by clients.
    options.InvalidModelStateResponseFactory = context =>
    {
        var timeProvider = context.HttpContext.RequestServices.GetRequiredService<TimeProvider>();
        var error = ErrorResponseFactory.FromModelState(
            context.HttpContext,
            context.ModelState,
            timeProvider.GetUtcNow().UtcDateTime);

        return new BadRequestObjectResult(error);
    };
});

builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
builder.Services.AddProblemDetails();

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "Banking Transfer API",
        Version = "v1",
        Description = "Money transfers between bank accounts, with idempotent retries and "
                      + "serialised concurrent access to account balances."
    });

    var xmlPath = Path.Combine(AppContext.BaseDirectory, $"{typeof(Program).Assembly.GetName().Name}.xml");
    if (File.Exists(xmlPath))
    {
        options.IncludeXmlComments(xmlPath);
    }
});

var app = builder.Build();

// Must be first: anything thrown further down the pipeline has to reach the global handler.
app.UseExceptionHandler();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI(options =>
    {
        options.SwaggerEndpoint("/swagger/v1/swagger.json", "Banking Transfer API v1");
        options.RoutePrefix = "swagger";
    });
}

app.MapControllers();

// Liveness probe, and a quick way to confirm the app is up without POSTing money around.
app.MapGet("/health", () => Results.Ok(new { status = "UP" })).ExcludeFromDescription();

await InitializeDatabaseAsync(app);

app.Run();

// ---------------------------------------------------------------------------------------------
static async Task InitializeDatabaseAsync(WebApplication app)
{
    // Skipped for integration tests, which create and seed their own isolated database file.
    if (!app.Configuration.GetValue("Database:InitializeOnStartup", true))
    {
        return;
    }

    await using var scope = app.Services.CreateAsyncScope();
    var initializer = scope.ServiceProvider.GetRequiredService<DatabaseInitializer>();

    // Dev/test state is disposable, so start every run from the six known accounts rather than
    // whatever the last run left behind. A deployed instance would set this to false.
    var reset = app.Configuration.GetValue("Database:ResetOnStartup", app.Environment.IsDevelopment());

    await initializer.InitializeAsync(reset);
}

/// <summary>Marker for <c>WebApplicationFactory</c> in the integration tests.</summary>
public partial class Program;
