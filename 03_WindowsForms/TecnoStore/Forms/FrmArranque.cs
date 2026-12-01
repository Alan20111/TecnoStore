using System;
using System.Drawing;
using System.Threading;
using System.Windows.Forms;
using TecnoStore.Data;
using TecnoStore.Utils;

namespace TecnoStore.Forms
{
    /// <summary>
    /// Pantalla de arranque: el ícono gira mientras se busca SQL Server y, la
    /// primera vez, mientras se crea la base. No pide nada al usuario.
    /// </summary>
    public class FrmArranque : Form
    {
        private readonly Marca.Lienzo lienzo = new Marca.Lienzo { Dock = DockStyle.Fill };
        private readonly System.Windows.Forms.Timer reloj = new System.Windows.Forms.Timer { Interval = 16 };
        private readonly DateTime inicio = DateTime.Now;
        private string mensaje = "Abriendo TecnoStore…";
        public Arranque.Resultado Resultado { get; private set; }
        public Exception Error { get; private set; }

        public FrmArranque()
        {
            AutoScaleMode = AutoScaleMode.None;
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(440, 320);
            BackColor = Tema.Tarjeta;
            ShowInTaskbar = true;
            Text = "TecnoStore";
            Icon = Marca.Icono;
            using (var p = Forma.Continua(new RectangleF(0, 0, 440, 320), Tema.RadioTarjeta)) Region = new Region(p);
            lienzo.Pintar = Pintar;
            Controls.Add(lienzo);
            reloj.Tick += (s, e) => lienzo.Invalidate();
            Shown += (s, e) =>
            {
                reloj.Start();
                new Thread(Trabajar) { IsBackground = true }.Start();
            };
        }

        private void Pintar(Graphics g)
        {
            g.Clear(Tema.Tarjeta);
            double s = (DateTime.Now - inicio).TotalSeconds;
            // Gira con un pulso suave: acelera y frena en cada vuelta
            double vuelta = s / 1.4, frac = vuelta - Math.Floor(vuelta);
            float grados = (float)(360 * (Math.Floor(vuelta) + (frac < 0.5 ? 4 * frac * frac * frac : 1 - Math.Pow(-2 * frac + 2, 3) / 2)));
            float entra = (float)Animacion.Resorte(Math.Min(1, s / 0.5));
            Marca.Dibujar(g, Width / 2f, 128, 112 * entra, grados);
            TextRenderer.DrawText(g, "TecnoStore", Tema.FuenteTitulo, new Rectangle(0, 200, Width, 40), Tema.Texto, TextFormatFlags.HorizontalCenter);
            TextRenderer.DrawText(g, mensaje, Tema.Fuente, new Rectangle(20, 246, Width - 40, 48), Tema.TextoSuave,
                                  TextFormatFlags.HorizontalCenter | TextFormatFlags.WordBreak | TextFormatFlags.EndEllipsis);
            using (var l = new Pen(Tema.Linea)) using (var p = Forma.Continua(new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f), Tema.RadioTarjeta)) g.DrawPath(l, p);
        }

        private void Trabajar()
        {
            try { Resultado = Arranque.Preparar(m => mensaje = m); }
            catch (Exception ex) { Error = ex; }
            // Que se alcance a ver al menos una vuelta
            int falta = 900 - (int)(DateTime.Now - inicio).TotalMilliseconds;
            if (falta > 0) Thread.Sleep(falta);
            try { BeginInvoke((Action)(() => { reloj.Stop(); DialogResult = DialogResult.OK; })); } catch (InvalidOperationException) { }
        }

        protected override void Dispose(bool disposing) { if (disposing) reloj.Dispose(); base.Dispose(disposing); }
    }
}
