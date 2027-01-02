using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;

[assembly: AssemblyTitle("AORUS 15G Thermal Control - Ayudante de actualizacion")]
[assembly: AssemblyDescription("Instala una actualizacion verificada y vuelve a abrir la aplicacion.")]
[assembly: AssemblyCompany("Proyecto independiente")]
[assembly: AssemblyProduct("AORUS 15G Thermal Control")]
[assembly: AssemblyCopyright("Copyright (c) 2026")]
[assembly: AssemblyVersion("1.6.0.0")]
[assembly: AssemblyFileVersion("1.6.0.0")]

namespace Aorus15GThermal.Updater
{
    internal static class Program
    {
        private const string AppName = "AORUS 15G Thermal Control";
        private const int ParentWaitMilliseconds = 90000;
        private const int InstallerWaitMilliseconds = 20 * 60 * 1000;
        private static string _logDirectory;

        [STAThread]
        private static int Main(string[] args)
        {
            try
            {
                return Run(args);
            }
            catch (Exception ex)
            {
                Log("ERROR", "Error no controlado: " + ex);
                ShowError("No se pudo completar la actualizacion.\n\n" + ex.Message);
                return 1;
            }
        }

        private static int Run(string[] args)
        {
            _logDirectory = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
                "Aorus15GThermal",
                "logs");

            string installer = GetOption(args, "--installer");
            string expectedSha = GetOption(args, "--sha256");
            string version = GetOption(args, "--version");
            string parentPidText = GetOption(args, "--parent-pid");
            string appPath = GetOption(args, "--app");

            if (string.IsNullOrEmpty(installer) || string.IsNullOrEmpty(expectedSha) ||
                string.IsNullOrEmpty(version) || string.IsNullOrEmpty(parentPidText) ||
                string.IsNullOrEmpty(appPath))
                throw new ArgumentException("Faltan argumentos obligatorios.");

            int parentPid;
            if (!int.TryParse(parentPidText, out parentPid) || parentPid <= 0)
                throw new ArgumentException("El PID del proceso padre no es valido.");
            if (!Regex.IsMatch(version, @"^[0-9]+\.[0-9]+\.[0-9]+$"))
                throw new ArgumentException("La version no tiene el formato X.Y.Z.");
            if (!Regex.IsMatch(expectedSha, @"^[0-9a-fA-F]{64}$"))
                throw new ArgumentException("El SHA-256 esperado no es valido.");

            string installerPath = Path.GetFullPath(installer);
            string appPathFull = Path.GetFullPath(appPath);
            string allowedRoot = Path.GetFullPath(Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
                "Aorus15GThermal",
                "Updates"));
            string rootPrefix = allowedRoot.TrimEnd(Path.DirectorySeparatorChar) +
                                Path.DirectorySeparatorChar;
            if (!installerPath.StartsWith(rootPrefix, StringComparison.OrdinalIgnoreCase))
                throw new ArgumentException("El instalador no esta dentro de la carpeta de actualizaciones.");
            if (!File.Exists(installerPath))
                throw new ArgumentException("No se encontro el instalador descargado.");
            if (!File.Exists(appPathFull))
                throw new ArgumentException("No se encontro la aplicacion que se debe volver a abrir.");

            Directory.CreateDirectory(_logDirectory);
            Log("INFO", "Ayudante iniciado para la version " + version +
                        " (PID padre " + parentPid + ").");

            if (!WaitForParent(parentPid))
            {
                Log("ERROR", "La aplicacion no se cerro a tiempo; no se instala nada.");
                ShowError("AORUS 15G Thermal Control no se cerro a tiempo.\n\n" +
                          "La actualizacion se cancelo y no se ha modificado ninguna version.");
                return 2;
            }

            try
            {
                string actualSha = ComputeSha256(installerPath);
                if (!string.Equals(actualSha, expectedSha, StringComparison.OrdinalIgnoreCase))
                {
                    Log("ERROR", "SHA-256 incorrecto para " + installerPath + ".");
                    ShowError("El instalador no supero la verificacion SHA-256.\n\n" +
                              "La actualizacion se cancelo y se volvera a abrir la version anterior.");
                    return RestartAfterFailure(appPathFull, 1);
                }

                string installerLog = Path.Combine(_logDirectory, "install-" + version + ".log");
                Log("INFO", "Ejecutando instalador: " + installerPath);
                var start = new ProcessStartInfo
                {
                    FileName = installerPath,
                    Arguments = "/VERYSILENT /SUPPRESSMSGBOXES /NORESTART /SP- /LOG=\"" +
                                installerLog + "\"",
                    WorkingDirectory = Path.GetDirectoryName(installerPath),
                    UseShellExecute = true
                };

                int exitCode;
                using (Process installerProcess = Process.Start(start))
                {
                    if (installerProcess == null)
                    {
                        Log("ERROR", "No se pudo iniciar el proceso del instalador.");
                        ShowError("No se pudo iniciar el instalador de la actualizacion.\n\n" +
                                  "Se volvera a abrir la version anterior.");
                        return RestartAfterFailure(appPathFull, 1);
                    }
                    if (!installerProcess.WaitForExit(InstallerWaitMilliseconds))
                    {
                        Log("ERROR", "El instalador no termino en el tiempo previsto.");
                        ShowError("El instalador tardo demasiado y aun puede seguir ejecutandose.\n\n" +
                                  "Revisa el Administrador de tareas o vuelve a abrir la aplicacion manualmente.");
                        return 2;
                    }
                    exitCode = installerProcess.ExitCode;
                }

                Log("INFO", "El instalador termino con codigo " + exitCode + ".");
                if (exitCode != 0)
                {
                    ShowError("El instalador termino con codigo " + exitCode + ".\n\n" +
                              "Se volvera a abrir la version anterior. El registro esta en:\n" + installerLog);
                    return RestartAfterFailure(appPathFull, 1);
                }

                if (!File.Exists(appPathFull))
                {
                    Log("ERROR", "El instalador termino correctamente pero no existe " + appPathFull + ".");
                    ShowError("La instalacion termino, pero no se encontro la aplicacion en:\n\n" +
                              appPathFull + "\n\nAbrela manualmente desde el acceso directo.");
                    return 1;
                }

                TryCleanupInstaller(installerPath);
                Log("INFO", "Actualizacion completada; abriendo " + appPathFull + ".");
                StartApplication(appPathFull);
                return 0;
            }
            catch (Exception ex)
            {
                Log("ERROR", "Fallo la actualizacion: " + ex);
                ShowError("No se pudo completar la actualizacion.\n\n" + ex.Message +
                          "\n\nSe volvera a abrir la version anterior.");
                return RestartAfterFailure(appPathFull, 1);
            }
        }

        private static bool WaitForParent(int parentPid)
        {
            try
            {
                using (Process parent = Process.GetProcessById(parentPid))
                {
                    if (!string.Equals(parent.ProcessName, "Aorus15GThermal",
                            StringComparison.OrdinalIgnoreCase))
                        return true;

                    Log("INFO", "Esperando a que termine la aplicacion (PID " + parentPid + ").");
                    return parent.WaitForExit(ParentWaitMilliseconds);
                }
            }
            catch (ArgumentException)
            {
                return true;
            }
            catch (Exception ex)
            {
                Log("WARN", "No se pudo esperar al proceso padre: " + ex.Message);
                return true;
            }
        }

        private static int RestartAfterFailure(string appPath, int exitCode)
        {
            try
            {
                if (File.Exists(appPath))
                {
                    Log("INFO", "Volviendo a abrir la version anterior: " + appPath);
                    StartApplication(appPath);
                }
                else
                {
                    Log("ERROR", "No se puede volver a abrir la app; no existe " + appPath + ".");
                }
            }
            catch (Exception ex)
            {
                Log("ERROR", "No se pudo volver a abrir la app: " + ex.Message);
            }
            return exitCode;
        }

        private static void StartApplication(string appPath)
        {
            var start = new ProcessStartInfo
            {
                FileName = appPath,
                WorkingDirectory = Path.GetDirectoryName(appPath),
                UseShellExecute = true
            };
            Process.Start(start);
        }

        private static void TryCleanupInstaller(string installerPath)
        {
            try
            {
                File.Delete(installerPath);
                string directory = Path.GetDirectoryName(installerPath);
                if (!string.IsNullOrEmpty(directory) &&
                    Directory.Exists(directory) &&
                    Directory.GetFileSystemEntries(directory).Length == 0)
                    Directory.Delete(directory);
            }
            catch (Exception ex)
            {
                Log("WARN", "No se pudo limpiar el instalador temporal: " + ex.Message);
            }
        }

        private static string ComputeSha256(string path)
        {
            using (var stream = new FileStream(
                path, FileMode.Open, FileAccess.Read, FileShare.Read, 1024 * 1024,
                FileOptions.SequentialScan))
            using (var sha = SHA256.Create())
            {
                byte[] hash = sha.ComputeHash(stream);
                var text = new StringBuilder(hash.Length * 2);
                for (int i = 0; i < hash.Length; i++)
                    text.Append(hash[i].ToString("x2"));
                return text.ToString();
            }
        }

        private static string GetOption(string[] args, string name)
        {
            for (int i = 0; i + 1 < args.Length; i++)
            {
                if (string.Equals(args[i], name, StringComparison.OrdinalIgnoreCase))
                    return args[i + 1];
            }
            return string.Empty;
        }

        private static void ShowError(string message)
        {
            try
            {
                MessageBox.Show(
                    message,
                    AppName + " - Actualizacion",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error);
            }
            catch
            {
            }
        }

        private static void Log(string level, string message)
        {
            try
            {
                if (string.IsNullOrEmpty(_logDirectory))
                {
                    _logDirectory = Path.Combine(
                        Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
                        "Aorus15GThermal",
                        "logs");
                }
                Directory.CreateDirectory(_logDirectory);
                string path = Path.Combine(_logDirectory, "updater.log");
                string line = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff") +
                              " [" + level + "] " + message + Environment.NewLine;
                File.AppendAllText(path, line, new UTF8Encoding(false));
            }
            catch
            {
            }
        }
    }
}
