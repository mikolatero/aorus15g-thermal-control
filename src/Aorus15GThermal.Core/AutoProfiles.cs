namespace Aorus15GThermal.Core;

/// <summary>Fuente de estado del sistema para los perfiles automáticos.</summary>
public interface ISystemStatusProvider
{
    /// <summary>
    /// Nombre del ejecutable en primer plano (por ejemplo "game.exe").
    /// Devuelve null si no se puede determinar; el controlador conserva entonces
    /// el estado de juego que tuviera.
    /// </summary>
    string? GetForegroundExecutableName();

    /// <summary>true = corriente alterna, false = batería, null = desconocido.</summary>
    bool? IsOnAcPower();
}

/// <summary>Implementación neutra para pruebas o entornos sin estado de energía.</summary>
public sealed class NullSystemStatusProvider : ISystemStatusProvider
{
    public string? GetForegroundExecutableName() => null;
    public bool? IsOnAcPower() => null;
}
