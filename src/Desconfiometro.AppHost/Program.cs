var builder = DistributedApplication.CreateBuilder(args);

// Postgres com pgvector: um banco, um schema por serviço (o schema é criado pelo próprio serviço).
var postgres = builder.AddPostgres("postgres")
    .WithImage("pgvector/pgvector")
    .WithImageTag("pg17");
var banco = postgres.AddDatabase("desconfiometro");

var rabbit = builder.AddRabbitMQ("rabbitmq")
    .WithManagementPlugin();

var coletor = builder.AddProject<Projects.Desconfiometro_Coletor>("coletor");
var agregador = builder.AddProject<Projects.Desconfiometro_Agregador>("agregador");
var laudo = builder.AddProject<Projects.Desconfiometro_Laudo>("laudo");
var notificador = builder.AddProject<Projects.Desconfiometro_Notificador>("notificador");
var api = builder.AddProject<Projects.Desconfiometro_Api>("api")
    .WithExternalHttpEndpoints();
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
