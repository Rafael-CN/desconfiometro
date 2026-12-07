using Desconfiometro.Laudo;
using Desconfiometro.ServiceDefaults;

// Worker com HTTP: /health (exigido pelo AppHost) e a leitura de laudos (MapLaudo).
var builder = WebApplication.CreateBuilder(args);
builder.AddServiceDefaults();
builder.AddLaudo();
builder.Services.AddHostedService<Worker>();

var app = builder.Build();
app.MapDefaultEndpoints();
app.MapLaudo();
app.Run();
