using Desconfiometro.ServiceDefaults;

var builder = WebApplication.CreateBuilder(args);
builder.AddServiceDefaults();

var app = builder.Build();
app.MapDefaultEndpoints();
app.MapGet("/", () => Results.Ok(new { servico = "desconfiometro-api" }));
app.Run();

// Exposto pra WebApplicationFactory nos testes de integração.
public partial class Program;
