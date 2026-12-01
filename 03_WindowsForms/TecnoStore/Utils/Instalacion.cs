using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Windows.Forms;

namespace TecnoStore.Utils
{
    /// <summary>
    /// Instalación desde un solo .exe, sin permisos de administrador: al abrirlo
    /// se copia a %LOCALAPPDATA%\Programs\TecnoStore, deja un acceso en el
    /// escritorio y en el menú Inicio, y se abre desde ahí. Si se descarga una
    /// versión nueva, la reemplaza. Desde Visual Studio no se instala.
    /// </summary>
    public static class Instalacion
    {
        public static readonly string Carpeta = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "TecnoStore");

        /// <summary>true = seguir en este proceso; false = ya se abrió la copia instalada.</summary>
        public static bool Asegurar(string[] args)
        {
            try
            {
                string actual = Path.GetFullPath(Application.ExecutablePath);
                string destino = Path.Combine(Carpeta, "TecnoStore.exe");
                bool desarrollo = Debugger.IsAttached || Array.IndexOf(args, "--aqui") >= 0
                                  || actual.IndexOf(@"\bin\Debug\", StringComparison.OrdinalIgnoreCase) >= 0
                                  || actual.IndexOf(@"\bin\Release\", StringComparison.OrdinalIgnoreCase) >= 0
                                  || Environment.OSVersion.Platform != PlatformID.Win32NT;
                if (desarrollo || string.Equals(actual, destino, StringComparison.OrdinalIgnoreCase)) return true;

                Directory.CreateDirectory(Carpeta);
                bool nueva = !File.Exists(destino) || Huella(actual) != Huella(destino);
                if (nueva)
                {
                    try
                    {
                        File.Copy(actual, destino, true);
                        string config = actual + ".config";
                        if (File.Exists(config)) File.Copy(config, destino + ".config", true);
                        // La copia hereda la marca "descargado de internet"; sin quitarla, Windows volvería a preguntar
                        DeleteFile(destino + ":Zone.Identifier");
                    }
                    catch (IOException) { /* está abierta: se usa la copia que ya existe */ }
                }
                if (!File.Exists(destino)) return true;   // no se pudo instalar: corre desde aquí

                if (nueva || !File.Exists(Acceso(Environment.SpecialFolder.DesktopDirectory)))
                {
                    CrearAcceso(Acceso(Environment.SpecialFolder.DesktopDirectory), destino);
                    CrearAcceso(Acceso(Environment.SpecialFolder.Programs), destino);
                }
                Process.Start(new ProcessStartInfo(destino) { WorkingDirectory = Carpeta, UseShellExecute = true });
                return false;
            }
            catch (Exception) { return true; }   // si algo falla, la app abre igual desde donde está
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool DeleteFile(string ruta);

        private static string Acceso(Environment.SpecialFolder carpeta) =>
            Path.Combine(Environment.GetFolderPath(carpeta), "TecnoStore.lnk");

        /// <summary>Acceso directo con WScript.Shell (viene en Windows), con el ícono del .exe.</summary>
        private static void CrearAcceso(string lnk, string destino)
        {
            try
            {
                Type tipo = Type.GetTypeFromProgID("WScript.Shell");
                if (tipo == null) return;
                object shell = Activator.CreateInstance(tipo);
                object acceso = tipo.InvokeMember("CreateShortcut", System.Reflection.BindingFlags.InvokeMethod, null, shell, new object[] { lnk });
                Type t = acceso.GetType();
                Action<string, object> poner = (n, v) => t.InvokeMember(n, System.Reflection.BindingFlags.SetProperty, null, acceso, new[] { v });
                poner("TargetPath", destino);
                poner("WorkingDirectory", Carpeta);
                poner("IconLocation", destino + ",0");
                poner("Description", "TecnoStore · tienda de tecnología y taller");
                t.InvokeMember("Save", System.Reflection.BindingFlags.InvokeMethod, null, acceso, null);
            }
            catch (Exception) { /* sin acceso directo: la app funciona igual */ }
        }

        private static string Huella(string ruta)
        {
            using (var sha = SHA256.Create())
            using (var f = File.OpenRead(ruta))
                return Convert.ToBase64String(sha.ComputeHash(f));
        }
    }
}
