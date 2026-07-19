using System.Text.Json.Serialization;
using MongoDB.Driver;
using NoSqlSchemaEvolution.Data;
using NoSqlSchemaEvolution.Endpoints;
using NoSqlSchemaEvolution.Services;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();
builder.Services.ConfigureHttpJsonOptions(options =>
{
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter());
});

var mongoSettings = builder.Configuration
    .GetSection(MongoDbSettings.SectionName)
    .Get<MongoDbSettings>() ?? new MongoDbSettings();

builder.Services.AddSingleton(mongoSettings);
builder.Services.AddSingleton<IMongoClient>(_ => new MongoClient(mongoSettings.ConnectionString));
builder.Services.AddSingleton(sp =>
{
    var client = sp.GetRequiredService<IMongoClient>();
    return client.GetDatabase(mongoSettings.DatabaseName);
});

builder.Services.AddSingleton<SchemaRepository>();
builder.Services.AddSingleton<DatasetRepository>();
builder.Services.AddSingleton<MongoJsonSchemaSync>();
builder.Services.AddSingleton<ISchemaEvolutionService, SchemaEvolutionService>();

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseHttpsRedirection();
app.MapIngestionEndpoints();

app.Run();
