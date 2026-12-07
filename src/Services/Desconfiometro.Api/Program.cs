using Desconfiometro.Api;
using Desconfiometro.ServiceDefaults;

var builder = WebApplication.CreateBuilder(args);
builder.AddServiceDefaults();
builder.AddApi();

var app = builder.Build();
app.MapDefaultEndpoints();
app.MapGet("/", () => Results.Ok(new { servico = "desconfiometro-api" }));
app.MapApi();
app.Run();

// Exposto pra WebApplicationFactory nos testes de integração.
public partial class Program;
