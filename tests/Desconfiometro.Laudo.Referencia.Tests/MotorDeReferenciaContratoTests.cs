using Desconfiometro.Domain;
using Desconfiometro.Laudo.Contrato;

namespace Desconfiometro.Laudo.Referencia.Tests;

/// <summary>O motor de referência cumpre o contrato comum a qualquer <see cref="ILaudoEngine"/> (ADR 0004).</summary>
public sealed class MotorDeReferenciaContratoTests : LaudoEngineContratoTestes
{
    protected override ILaudoEngine CriarMotor() => new MotorDeReferencia();
}
