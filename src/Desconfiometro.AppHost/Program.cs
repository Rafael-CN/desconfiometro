var builder = DistributedApplication.CreateBuilder(args);

// Dados persistentes são opcionais. Com os parâmetros postgres-password e rabbitmq-password em
// user-secrets, Postgres e RabbitMQ usam senha fixa e volume de dados (o Aspire sorteia a senha a cada
// execução e um volume antigo recusaria a nova). Sem eles, sobe sem volume e com senha sorteada.
// Ver "Dados locais" no README.
var senhaPostgres = ParametroOpcional("postgres-password");
var senhaRabbit = ParametroOpcional("rabbitmq-password");

// Postgres com pgvector: um banco, um schema por serviço (o schema é criado pelo próprio serviço).
var postgres = builder.AddPostgres("postgres", password: senhaPostgres)
    .WithImage("pgvector/pgvector")
    .WithImageTag("pg17");
if (senhaPostgres is not null)
{
    postgres.WithDataVolume();
}
var banco = postgres.AddDatabase("desconfiometro");

var rabbit = builder.AddRabbitMQ("rabbitmq", password: senhaRabbit)
    .WithManagementPlugin();
if (senhaRabbit is not null)
{
    rabbit.WithDataVolume();
}

var coletor = builder.AddProject<Projects.Desconfiometro_Coletor>("coletor");
var agregador = builder.AddProject<Projects.Desconfiometro_Agregador>("agregador");
var laudo = builder.AddProject<Projects.Desconfiometro_Laudo>("laudo");
var notificador = builder.AddProject<Projects.Desconfiometro_Notificador>("notificador");
var api = builder.AddProject<Projects.Desconfiometro_Api>("api")
    .WithExternalHttpEndpoints()
    .WithReference(laudo);
var painel = builder.AddProject<Projects.Desconfiometro_Painel>("painel")
    .WithExternalHttpEndpoints()
    .WithReference(api)
    .WaitFor(api);

foreach (var servico in new[] { coletor, agregador, laudo, notificador, api, painel })
{
    servico
        .WithHttpHealthCheck("/health")
        .WithReference(rabbit).WaitFor(rabbit);
}

foreach (var servico in new[] { coletor, agregador, laudo, notificador, api })
{
    servico.WithReference(banco).WaitFor(banco);
}

builder.Build().Run();

IResourceBuilder<ParameterResource>? ParametroOpcional(string nome) =>
    string.IsNullOrEmpty(builder.Configuration[$"Parameters:{nome}"])
        ? null
        : builder.AddParameter(nome, secret: true);
