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

        /// <summary>
        /// Versión de los scripts que espera esta app (Configuracion.VERSION_BASE en
        /// 04_DatosDemo.sql). Súbanla cuando cambien tablas, datos demo o contraseñas.
        /// </summary>
        public const int VersionBase = 3;

        /// <summary>Usuarios de prueba: si se bloquearon por intentos fallidos, se desbloquean al abrir la app.</summary>
        private static readonly string[] UsuariosDemo = { "admin", "csupervisor", "loperador", "fconsulta", "smendez" };

        public class Resultado
        {
            public string Servidor;
            public bool Creada;
            public string Aviso;   // por ejemplo, si no se pudieron crear los logins por rol
            public bool Actualizada;   // era de una versión anterior y se volvió a crear
            public string Respaldo;    // archivo .bak de la base anterior (si se pudo hacer)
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
                if (existe == true) { Recordar(servidor); return AlDia(servidor, aviso); }
                if (primero == null) primero = servidor;    // responde, pero sin la base
            }
            if (primero == null) return null;

            aviso("Preparando TecnoStore por primera vez…");
            var r = InstaladorBase.Instalar(primero, paso => aviso("Creando la base de datos… " + Paso(paso)));
            Recordar(primero);
            return new Resultado { Servidor = primero, Creada = true, Aviso = r.SeguridadOk ? null : r.AvisoSeguridad };
        }

        /// <summary>
        /// La base ya existe: si es de una versión anterior (otras contraseñas, tablas
        /// u objetos que faltan), se respalda y se vuelve a crear; después se
        /// desbloquean los usuarios de prueba que se hayan bloqueado.
        /// </summary>
        private static Resultado AlDia(string servidor, Action<string> aviso)
        {
            var r = new Resultado { Servidor = servidor };
            int version = Version(servidor);
            if (version >= 0 && version < VersionBase)
            {
                aviso("Actualizando la base a la versión nueva…");
                string respaldo = Respaldar(servidor);
                var inst = InstaladorBase.Instalar(servidor, paso => aviso("Actualizando la base de datos… " + Paso(paso)), reemplazar: true);
                r.Creada = true;
                r.Actualizada = true;
                r.Respaldo = respaldo;
                r.Aviso = inst.SeguridadOk ? null : inst.AvisoSeguridad;
            }
            Desbloquear(servidor);
            return r;
        }

        /// <summary>Versión de la base (1 si no la trae: es anterior a que existiera); -1 si no se pudo leer.</summary>
        private static int Version(string servidor)
        {
            try
            {
                using (var cn = new SqlConnection(Cadena(servidor, "TecnoStore")))
                using (var cmd = new SqlCommand(@"SELECT CASE WHEN OBJECT_ID('dbo.Configuracion') IS NULL OR OBJECT_ID('dbo.usp_PermisosApp') IS NULL THEN 1
                                                    ELSE ISNULL((SELECT TRY_CAST(valor AS INT) FROM dbo.Configuracion WHERE clave = 'VERSION_BASE'), 1) END", cn))
                {
                    cn.Open();
                    return Convert.ToInt32(cmd.ExecuteScalar());
                }
            }
            catch (Exception) { return -1; }   // sin acceso: se usa como esté
        }

        /// <summary>Copia de seguridad antes de reemplazar la base (en la carpeta de respaldos de SQL Server).</summary>
        private static string Respaldar(string servidor)
        {
            string archivo = "TecnoStore_antes_de_actualizar_" + DateTime.Now.ToString("yyyyMMdd_HHmm") + ".bak";
            try
            {
                using (var cn = new SqlConnection(Cadena(servidor, "master")))
                using (var cmd = new SqlCommand("BACKUP DATABASE TecnoStore TO DISK = @a WITH COPY_ONLY, INIT", cn) { CommandTimeout = 300 })
                {
                    cmd.Parameters.AddWithValue("@a", archivo);
                    cn.Open();
                    cmd.ExecuteNonQuery();
                }
                return archivo;
            }
            catch (Exception) { return null; }   // sin respaldo no se detiene: es la base de prueba
        }

        /// <summary>
        /// Usuarios de prueba bloqueados por 5 intentos fallidos que siguen con la
        /// contraseña 1234: se reactivan. Un usuario que el Administrador desactivó
        /// a mano (sin intentos fallidos) se queda como está.
        /// </summary>
        private static void Desbloquear(string servidor)
        {
            try
            {
                using (var cn = new SqlConnection(Cadena(servidor, "TecnoStore")))
                using (var cmd = new SqlCommand(@"UPDATE Usuario SET activo = 1, intentos_fallidos = 0
                    WHERE activo = 0 AND intentos_fallidos >= 5 AND hash_contrasena = HASHBYTES('SHA2_256', '1234')
                      AND nombre_usuario IN (" + string.Join(",", UsuariosDemo.Select((u, i) => "@u" + i)) + ")", cn))
                {
                    for (int i = 0; i < UsuariosDemo.Length; i++) cmd.Parameters.AddWithValue("@u" + i, UsuariosDemo[i]);
                    cn.Open();
                    cmd.ExecuteNonQuery();
                }
            }
            catch (Exception) { /* sin permiso: queda como está */ }
        }

        private static string Cadena(string servidor, string baseDatos)
        {
            var b = new SqlConnectionStringBuilder { DataSource = servidor, InitialCatalog = baseDatos, IntegratedSecurity = true, ConnectTimeout = 15 };
            Db.SoloPruebas?.Invoke(b);
            return b.ConnectionString;
        }

        private static string Paso(string script)
        {
            // "3 de 9": cuánto falta, sin nombres técnicos
            int i = Array.IndexOf(new[] { "01_CrearBase", "02_CrearTablas", "03_Alter_Constraints", "04_DatosDemo", "06_Vistas",
                                          "08_StoredProcedures", "09_Functions", "10_Triggers", "13_HistorialDemo", "07_Seguridad" }, script);
            return (i + 1) + " de 10";
        }

        /// <summary>null = no responde; true/false = responde y tiene (o no) la base TecnoStore.</summary>
        private static bool? Probar(string servidor)
        {
            var b = new SqlConnectionStringBuilder
            {
                DataSource = servidor, InitialCatalog = "master", IntegratedSecurity = true,
                // LocalDB tarda en despertar la primera vez
                ConnectTimeout = servidor.StartsWith("(localdb)", StringComparison.OrdinalIgnoreCase) ? 20 : 4,
            };
            Db.SoloPruebas?.Invoke(b);
            string cs = b.ConnectionString;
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
