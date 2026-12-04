using Desconfiometro.Coleta.Fake;
using Desconfiometro.Coletor;
using Desconfiometro.ServiceDefaults;

// Worker com um endpoint HTTP mínimo só pra health check (/health), exigido pelo AppHost.
var builder = WebApplication.CreateBuilder(args);
builder.AddServiceDefaults();
builder.AddColetor();

// Fontes privadas entram como plugin e se registram como IPriceSource. Em desenvolvimento, as fakes geram ofertas sem rede.
if (builder.Environment.IsDevelopment())
{
    builder.Services.AddFontesFake();
}

var app = builder.Build();
app.MapDefaultEndpoints();
app.Run();