using ClinQuery.Api;
using ClinQuery.Api.Data;
using ClinQuery.Api.Endpoints;
using Dapper;
using Npgsql;

var builder = WebApplication.CreateBuilder(args);

var connectionString = builder.Configuration.GetConnectionString("ClinQuery")
    ?? throw new InvalidOperationException("接続文字列 ConnectionStrings:ClinQuery が設定されていません。");

builder.Services.AddSingleton(NpgsqlDataSource.Create(connectionString));
builder.Services.AddScoped<PatientRepository>();
builder.Services.AddScoped<LookupRepository>();
builder.Services.AddScoped<StatsRepository>();
builder.Services.ConfigureHttpJsonOptions(options => JsonConfig.Apply(options.SerializerOptions));
builder.Services.AddProblemDetails();
builder.Services.AddOpenApi();

// SQL の snake_case 列名（birth_date）を C# のプロパティ（BirthDate）に対応させる
DefaultTypeMap.MatchNamesWithUnderscores = true;

var app = builder.Build();

app.UseExceptionHandler();
app.UseStatusCodePages();

if (app.Environment.IsDevelopment())
{
    // API 定義を /openapi/v1.json で確認できる
    app.MapOpenApi();
}

app.MapGet("/api/health", () => Results.Ok(new { status = "ok" }));
app.MapPatientEndpoints();
app.MapLookupEndpoints();
app.MapStatsEndpoints();

app.Run();
