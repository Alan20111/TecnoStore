using System;
using System.Collections.Generic;
using System.Data.SqlClient;
using System.IO;
using System.Linq;
using Microsoft.Win32;

namespace TecnoStore.Data
{
    /// <summary>
    /// Arranque sin configurar nada: busca SQL Server en esta PC (el que se usó
    /// la última vez, localhost, .\SQLEXPRESS, LocalDB y las instancias que
    /// registra Windows), se queda con el que ya tiene la base TecnoStore y, si
    /// ninguno la tiene, la crea con los scripts que trae el .exe.
    /// </summary>
    public static class Arranque
    {
        public static readonly string ArchivoServidor = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "TecnoStore", "servidor.txt");

        public class Resultado
        {
            public string Servidor;
            public bool Creada;
            public string Aviso;   // por ejemplo, si no se pudieron crear los logins por rol
        }

        /// <summary>Devuelve el servidor listo para usarse, o null si en esta PC no hay SQL Server.</summary>
        public static Resultado Preparar(Action<string> aviso)
        {
            string primero = null;
            foreach (var servidor in Candidatos())
            {
                aviso("Buscando SQL Server: " + servidor);
                bool? existe = Probar(servidor);
                if (existe == null) continue;               // no responde
                if (existe == true) { Recordar(servidor); return new Resultado { Servidor = servidor }; }
                if (primero == null) primero = servidor;    // responde, pero sin la base
            }
            if (primero == null) return null;

            aviso("Preparando TecnoStore por primera vez…");
            var r = InstaladorBase.Instalar(primero, paso => aviso("Creando la base: " + Paso(paso)));
            Recordar(primero);
            return new Resultado { Servidor = primero, Creada = true, Aviso = r.SeguridadOk ? null : r.AvisoSeguridad };
        }

        private static string Paso(string script)
        {
            switch (script)
            {
                case "01_CrearBase": return "base";
                case "02_CrearTablas": return "tablas";
                case "03_Alter_Constraints": return "reglas";
                case "04_DatosDemo": return "datos de ejemplo";
                case "06_Vistas": return "vistas";
                case "08_StoredProcedures": return "procedimientos";
                case "09_Functions": return "funciones";
                case "10_Triggers": return "triggers";
                default: return "permisos";
            }
        }

        /// <summary>null = no responde; true/false = responde y tiene (o no) la base TecnoStore.</summary>
        private static bool? Probar(string servidor)
        {
            var cs = new SqlConnectionStringBuilder
            {
                DataSource = servidor, InitialCatalog = "master", IntegratedSecurity = true,
                // LocalDB tarda en despertar la primera vez
                ConnectTimeout = servidor.StartsWith("(localdb)", StringComparison.OrdinalIgnoreCase) ? 20 : 4,
            }.ConnectionString;
            try
            {
                using (var cn = new SqlConnection(cs))
                using (var cmd = new SqlCommand("SELECT DB_ID(N'TecnoStore')", cn))
                {
                    cn.Open();
                    return cmd.ExecuteScalar() != DBNull.Value;
                }
            }
            catch (Exception) { return null; }
        }

        private static IEnumerable<string> Candidatos()
        {
            var lista = new List<string>();
            try { if (File.Exists(ArchivoServidor)) lista.Add(File.ReadAllText(ArchivoServidor).Trim()); } catch (IOException) { }
            lista.Add(Db.ServidorConfigurado());
            lista.Add("localhost");
            lista.Add(@".\SQLEXPRESS");
            lista.AddRange(Registradas());
            lista.Add(@"(localdb)\MSSQLLocalDB");
            return lista.Where(x => !string.IsNullOrWhiteSpace(x)).Distinct(StringComparer.OrdinalIgnoreCase);
        }

        /// <summary>Instancias de SQL Server instaladas en esta PC (las que Windows tiene registradas).</summary>
        private static IEnumerable<string> Registradas()
        {
            var nombres = new List<string>();
            foreach (var vista in new[] { RegistryView.Registry64, RegistryView.Registry32 })
            {
                try
                {
                    using (var raiz = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, vista))
                    using (var k = raiz.OpenSubKey(@"SOFTWARE\Microsoft\Microsoft SQL Server\Instance Names\SQL"))
                        if (k != null)
                            nombres.AddRange(k.GetValueNames().Select(n => n.Equals("MSSQLSERVER", StringComparison.OrdinalIgnoreCase) ? "localhost" : @".\" + n));
                }
                catch (Exception) { /* sin permiso o sin registro (no es Windows) */ }
            }
            return nombres;
        }

        public static void Recordar(string servidor)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(ArchivoServidor));
                File.WriteAllText(ArchivoServidor, servidor);
            }
            catch (IOException) { /* recordarlo es opcional */ }
            catch (UnauthorizedAccessException) { }
        }
    }
}
