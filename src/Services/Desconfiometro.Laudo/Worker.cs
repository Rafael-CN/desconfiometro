namespace Desconfiometro.Laudo;

/// <summary>Laço do serviço Laudo. Vazio no esqueleto; a lógica entra nos cards do épico.</summary>
public sealed class Worker : BackgroundService
{
    protected override Task ExecuteAsync(CancellationToken stoppingToken) => Task.CompletedTask;
}
