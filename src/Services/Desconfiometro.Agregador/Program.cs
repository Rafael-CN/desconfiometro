using Desconfiometro.Agregador;
using Desconfiometro.ServiceDefaults;

// Worker com um endpoint HTTP mínimo só pra health check (/health), exigido pelo AppHost.
var builder = WebApplication.CreateBuilder(args);
builder.AddServiceDefaults();
builder.AddAgregador();
builder.Services.AddHostedService<Worker>();

var app = builder.Build();
app.MapDefaultEndpoints();
app.Run();
