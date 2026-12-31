using System.Runtime.InteropServices;
using System.Security.Principal;

namespace Aorus15GThermal;

public sealed class StartupRegistrationStatus
{
    public bool Supported { get; init; }
    public bool Installed { get; init; }
    public bool Enabled { get; init; }
    public bool PathMatches { get; init; }
    public string Detail { get; init; } = string.Empty;
    public string TaskPath { get; init; } = string.Empty;
}

/// <summary>
/// Inicio con Windows en la bandeja mediante una tarea programada al iniciar
/// sesión, con privilegios altos y token interactivo. Así la app arranca sin
/// solicitar UAC en cada inicio de sesión. Solo se usa desde la app publicada.
/// </summary>
public static class WindowsStartupManager
{
    public const string TaskName = "Aorus15GThermal";
    private const int TaskCreateOrUpdate = 6;
    private const int TaskLogonInteractiveToken = 3;
    private const int TaskTriggerLogon = 9;
    private const int TaskActionExec = 0;
    private const int TaskRunLevelHighest = 1;
    private const int TaskInstancesIgnoreNew = 2;
    private const int TaskNotFound = unchecked((int)0x80070002);

    public static StartupRegistrationStatus GetStatus(string? executablePath = null)
    {
        executablePath ??= Environment.ProcessPath;
        try
        {
            dynamic service = Connect();
            dynamic folder = service.GetFolder("\\");
            dynamic task;
            try
            {
                task = folder.GetTask(TaskName);
            }
            catch (Exception ex) when (ex.HResult == TaskNotFound)
            {
                return new StartupRegistrationStatus
                {
                    Supported = true,
                    Installed = false,
                    Detail = "No configurado."
                };
            }

            bool enabled = task.Enabled;
            string actionPath = string.Empty;
            try
            {
                dynamic actions = task.Definition.Actions;
                if (actions.Count > 0)
                {
                    dynamic action = actions.Item(1);
                    if (action.Type == TaskActionExec) actionPath = action.Path ?? string.Empty;
                }
            }
            catch
            {
            }
            var matches = !string.IsNullOrWhiteSpace(actionPath) &&
                          !string.IsNullOrWhiteSpace(executablePath) &&
                          string.Equals(Path.GetFullPath(actionPath), Path.GetFullPath(executablePath!),
                              StringComparison.OrdinalIgnoreCase);
            return new StartupRegistrationStatus
            {
                Supported = true,
                Installed = true,
                Enabled = enabled && matches,
                PathMatches = matches,
                TaskPath = actionPath,
                Detail = !matches
                    ? $"La tarea existe pero apunta a otro ejecutable: {actionPath}"
                    : enabled ? "Tarea programada activa." : "Tarea programada desactivada."
            };
        }
        catch (Exception ex)
        {
            return new StartupRegistrationStatus
            {
                Supported = false,
                Detail = "No se pudo consultar la tarea programada: " + ex.Message
            };
        }
    }

    public static bool SetEnabled(bool enabled, string executablePath, out string error)
    {
        error = string.Empty;
        try
        {
            if (!File.Exists(executablePath))
            {
                error = "No se encuentra el ejecutable: " + executablePath;
                return false;
            }
            if (!Path.GetFileName(executablePath).Equals("Aorus15GThermal.exe", StringComparison.OrdinalIgnoreCase))
            {
                error = "El inicio con Windows solo se puede configurar desde el ejecutable publicado Aorus15GThermal.exe.";
                return false;
            }

            dynamic service = Connect();
            dynamic folder = service.GetFolder("\\");
            if (!enabled)
            {
                try
                {
                    folder.DeleteTask(TaskName, 0);
                }
                catch (Exception ex) when (ex.HResult == TaskNotFound)
                {
                }
                return true;
            }

            var user = WindowsIdentity.GetCurrent().Name;
            dynamic definition = service.NewTask(0);
            definition.RegistrationInfo.Description =
                "AORUS 15G Thermal Control: inicio en la bandeja con privilegios de administrador.";
            definition.RegistrationInfo.Author = "AORUS 15G Thermal Control";
            definition.Principal.UserId = user;
            definition.Principal.LogonType = TaskLogonInteractiveToken;
            definition.Principal.RunLevel = TaskRunLevelHighest;

            dynamic trigger = definition.Triggers.Create(TaskTriggerLogon);
            trigger.UserId = user;
            trigger.Enabled = true;
            trigger.Delay = "PT8S";

            dynamic action = definition.Actions.Create(TaskActionExec);
            action.Path = Path.GetFullPath(executablePath);
            action.Arguments = "--tray";
            action.WorkingDirectory = Path.GetDirectoryName(Path.GetFullPath(executablePath)) ?? string.Empty;

            definition.Settings.Enabled = true;
            definition.Settings.ExecutionTimeLimit = "PT0S";
            definition.Settings.DisallowStartIfOnBatteries = false;
            definition.Settings.StopIfGoingOnBatteries = false;
            definition.Settings.MultipleInstances = TaskInstancesIgnoreNew;
            definition.Settings.StartWhenAvailable = true;

            folder.RegisterTaskDefinition(
                TaskName, definition, TaskCreateOrUpdate, null, null, TaskLogonInteractiveToken);
            return true;
        }
        catch (COMException ex)
        {
            error = "Windows rechazó la tarea programada: " + ex.Message;
            return false;
        }
        catch (Exception ex)
        {
            error = ex.Message;
            return false;
        }
    }

    private static dynamic Connect()
    {
        var type = Type.GetTypeFromProgID("Schedule.Service")
                   ?? throw new InvalidOperationException("El Programador de tareas de Windows no está disponible.");
        dynamic service = Activator.CreateInstance(type)
                          ?? throw new InvalidOperationException("No se pudo crear el servicio del Programador de tareas.");
        service.Connect();
        return service;
    }
}
