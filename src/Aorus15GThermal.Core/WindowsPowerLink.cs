namespace Aorus15GThermal.Core;

/// <summary>
/// Modos de energía de Windows que la app puede aplicar junto al perfil de
/// ventiladores. Los GUID corresponden a los modos de energía (overlay) de
/// Windows 10/11: mejor eficiencia, equilibrado y mejor rendimiento.
/// </summary>
public enum WindowsPowerMode
{
    Unknown,
    BestEfficiency,
    Balanced,
    BestPerformance
}

public static class WindowsPowerLink
{
    public static WindowsPowerMode ForProfile(FanMode mode) => mode switch
    {
        FanMode.Quiet => WindowsPowerMode.BestEfficiency,
        FanMode.Gaming or FanMode.Turbo => WindowsPowerMode.BestPerformance,
        _ => WindowsPowerMode.Balanced
    };

    public static string Label(WindowsPowerMode mode) => mode switch
    {
        WindowsPowerMode.BestEfficiency => "Mejor eficiencia",
        WindowsPowerMode.Balanced => "Equilibrado",
        WindowsPowerMode.BestPerformance => "Mejor rendimiento",
        _ => "Desconocido"
    };
}
