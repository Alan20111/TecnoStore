using System;
using System.Diagnostics;
using System.Globalization;
using System.Threading;
using System.Windows.Forms;
using TecnoStore.Data;
using TecnoStore.Forms;
using TecnoStore.Utils;

namespace TecnoStore
{
    internal static class Program
    {
        [STAThread]
        private static void Main(string[] args)
        {
            // Moneda y fechas en formato mexicano sin importar la configuración de la PC
            Thread.CurrentThread.CurrentCulture = new CultureInfo("es-MX");
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            // 1) Se instala sola y deja el acceso en el escritorio (la primera vez)
            if (!Instalacion.Asegurar(args)) return;

            // 2) Busca SQL Server y, si hace falta, crea la base: no hay nada que configurar
            while (!Preparar()) { }

            while (true)
            {
                using (var login = new FrmLogin())
                {
                    if (login.ShowDialog() != DialogResult.OK) return;
                }
                using (var principal = new FrmPrincipal())
                {
                    Application.Run(principal);
                    if (!principal.CerrarSesion) return;   // "Salir" vuelve al login
                }
            }
        }

        /// <summary>true cuando hay servidor (o el usuario decidió seguir sin él).</summary>
        private static bool Preparar()
        {
            using (var arranque = new FrmArranque())
            {
                arranque.ShowDialog();
                if (arranque.Error != null)
                {
                    Ui.Error(arranque.Error, "No se pudo preparar la base");
                    return true;   // en el login se puede elegir otro servidor
                }
                if (arranque.Resultado != null)
                {
                    Db.Servidor = arranque.Resultado.Servidor;
                    if (arranque.Resultado.Aviso != null)
                        Ui.Info("La base quedó lista. No se pudieron crear los usuarios por rol de SQL Server; la app funciona igual.\n\nDetalle: " + arranque.Resultado.Aviso);
                    return true;
                }
            }
            // En esta PC no hay SQL Server
            var r = MessageBox.Show(
                "TecnoStore necesita SQL Server y no se encontró en esta computadora.\n\n" +
                "Instalen SQL Server Express (es gratis; la opción \"Básica\" sirve) y vuelvan a abrir TecnoStore: " +
                "la base se crea sola.\n\n¿Abrir la página de descarga?",
                "Falta SQL Server", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Information);
            if (r == DialogResult.Yes)
            {
                try { Process.Start(new ProcessStartInfo("https://www.microsoft.com/sql-server/sql-server-downloads") { UseShellExecute = true }); }
                catch (Exception) { /* sin navegador */ }
                Environment.Exit(0);
            }
            if (r == DialogResult.Cancel) Environment.Exit(0);
            return true;   // "No": abre el login para escribir un servidor a mano
        }
    }
}
