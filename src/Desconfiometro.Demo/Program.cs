using Desconfiometro.Demo;
using Desconfiometro.Domain;
using Desconfiometro.Laudo.Referencia;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;

var builder = WebAssemblyHostBuilder.CreateDefault(args);
builder.RootComponents.Add<App>("#app");
builder.RootComponents.Add<HeadOutlet>("head::after");

// A demo usa sempre o motor de referência: o de produção nunca vai para o navegador.
builder.Services.AddSingleton<ILaudoEngine, MotorDeReferencia>();

await builder.Build().RunAsync();
