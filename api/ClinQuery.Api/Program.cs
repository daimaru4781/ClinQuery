using ClinQuery.Api.Audit;
using ClinQuery.Api;
using ClinQuery.Api.Auth;
using ClinQuery.Api.Data;
using ClinQuery.Api.Endpoints;
using Dapper;
using Npgsql;
using ClinQuery.Api.Templates;

// 管理用コマンド（reset-password など）として起動されたときは、Web サーバーは起動しない
var isCommand = AdminCommands.IsCommand(args);
var builder = WebApplication.CreateBuilder(isCommand ? Array.Empty<string>() : args);

var connectionString = builder.Configuration.GetConnectionString("ClinQuery")
    ?? throw new InvalidOperationException("接続文字列 ConnectionStrings:ClinQuery が設定されていません。");

builder.Services.AddSingleton(NpgsqlDataSource.Create(connectionString));
builder.Services.AddScoped<PatientRepository>();
builder.Services.AddScoped<LookupRepository>();
builder.Services.AddScoped<StatsRepository>();
builder.Services.AddScoped<TemplateRepository>();
builder.Services.ConfigureHttpJsonOptions(options => JsonConfig.Apply(options.SerializerOptions));
builder.Services.AddProblemDetails();
builder.Services.AddOpenApi();
builder.Services.AddClinQueryAuth();
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<AuditLog>();

// SQL の snake_case 列名（birth_date）を C# のプロパティ（BirthDate）に対応させる
DefaultTypeMap.MatchNamesWithUnderscores = true;

var app = builder.Build();

app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseAuthentication();
app.UseAuthorization();

if (app.Environment.IsDevelopment())
{
    // API 定義を /openapi/v1.json で確認できる
    app.MapOpenApi();
}

app.MapGet("/api/health", () => Results.Ok(new { status = "ok" })).AllowAnonymous();
app.MapAuthEndpoints();
app.MapUserEndpoints();
app.MapAuditEndpoints();
app.MapPatientEndpoints();
app.MapLookupEndpoints();
app.MapStatsEndpoints();
app.MapTemplateEndpoints();

// 監査ログと利用者のテーブルを用意し、最初の管理者がいなければ作る
await AuditSchema.EnsureAsync(app.Services);
await AuthSchema.EnsureAsync(app.Services, app.Configuration, app.Logger);
await TemplateSchema.EnsureAsync(app.Services);

if (isCommand)
{
    return await AdminCommands.RunAsync(args, app.Services);
}

app.Run();
return 0;
