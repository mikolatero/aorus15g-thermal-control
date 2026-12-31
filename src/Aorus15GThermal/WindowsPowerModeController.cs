using System.Runtime.InteropServices;
using Aorus15GThermal.Core;

namespace Aorus15GThermal;

/// <summary>
/// Aplica los modos de energía (overlay) de Windows 10/11 mediante la API
/// oficial powrprof. No toca el perfil de firmware ni los límites de potencia.
/// </summary>
public sealed class WindowsPowerModeController
{
    private static readonly Guid BestEfficiencyGuid = new("961cc777-2547-4f9d-8174-7d86181b8a7a");
    private static readonly Guid BestPerformanceGuid = new("ded574b5-45a0-4f42-8737-46345c09c238");

    [DllImport("powrprof.dll")]
    private static extern uint PowerGetEffectiveOverlayScheme(out Guid schemeGuid);

    [DllImport("powrprof.dll")]
    private static extern uint PowerSetActiveOverlayScheme(Guid schemeGuid);

    public WindowsPowerModeController()
    {
        try
        {
            var result = PowerGetEffectiveOverlayScheme(out var current);
            if (result == 0)
            {
                IsAvailable = true;
                OriginalMode = FromGuid(current);
            }
        }
        catch (DllNotFoundException)
        {
            IsAvailable = false;
        }
        catch (EntryPointNotFoundException)
        {
            IsAvailable = false;
        }
        catch
        {
            IsAvailable = false;
        }
    }

    public bool IsAvailable { get; }
    public WindowsPowerMode OriginalMode { get; } = WindowsPowerMode.Unknown;

    public WindowsPowerMode GetCurrentMode()
    {
        if (!IsAvailable) return WindowsPowerMode.Unknown;
        try
        {
            return PowerGetEffectiveOverlayScheme(out var current) == 0
                ? FromGuid(current)
                : WindowsPowerMode.Unknown;
        }
        catch
        {
            return WindowsPowerMode.Unknown;
        }
    }

    public bool TrySet(WindowsPowerMode mode, out string error)
    {
        error = string.Empty;
        if (!IsAvailable)
        {
            error = "El modo de energía de Windows no está disponible en esta versión del sistema.";
            return false;
        }
        try
        {
            Guid? guid = mode switch
            {
                WindowsPowerMode.BestEfficiency => BestEfficiencyGuid,
                WindowsPowerMode.Balanced => Guid.Empty,
                WindowsPowerMode.BestPerformance => BestPerformanceGuid,
                _ => null
            };
            if (guid is null)
            {
                error = "Modo de energía de Windows no válido.";
                return false;
            }
            var result = PowerSetActiveOverlayScheme(guid.Value);
            if (result == 0) return true;
            error = $"Windows devolvió el código {result}.";
            return false;
        }
        catch (Exception ex)
        {
            error = ex.Message;
            return false;
        }
    }

    public bool TryRestoreOriginal(out string error)
    {
        error = string.Empty;
        if (!IsAvailable || OriginalMode == WindowsPowerMode.Unknown)
        {
            error = "No se conoce el modo de energía original de Windows.";
            return false;
        }
        return TrySet(OriginalMode, out error);
    }

    private static WindowsPowerMode FromGuid(Guid guid)
    {
        if (guid == BestEfficiencyGuid) return WindowsPowerMode.BestEfficiency;
        if (guid == BestPerformanceGuid) return WindowsPowerMode.BestPerformance;
        if (guid == Guid.Empty) return WindowsPowerMode.Balanced;
        return WindowsPowerMode.Unknown;
    }
}
