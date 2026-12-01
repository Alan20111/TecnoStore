using System;
using System.Drawing;
using System.Windows.Forms;

namespace TecnoStore.Utils
{
    /// <summary>
    /// Pregunta con el estilo de la app (igual que la de la vista previa): la
    /// ventana de atrás se atenúa y aparece una tarjeta blanca redondeada con la
    /// bolsita, un título grande, una explicación corta y dos botones grandes.
    /// Enter acepta, Esc o clic fuera de la tarjeta cancelan.
    /// </summary>
    public class Pregunta : Form
    {
        private readonly string titulo, mensaje;
        private readonly Button si, no;

        private Pregunta(string titulo, string mensaje, string textoSi, string textoNo, bool peligro)
        {
            this.titulo = titulo; this.mensaje = mensaje;
            AutoScaleMode = AutoScaleMode.None;
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            BackColor = Tema.Tarjeta;
            KeyPreview = true;
            ClientSize = new Size(460, 318);
            DoubleBuffered = true;
            Text = titulo;
            if (Marca.Icono != null) Icon = Marca.Icono;
            using (var p = Forma.Continua(new RectangleF(0, 0, 460, 318), Tema.RadioTarjeta)) Region = new Region(p);

            no = new Button { Text = textoNo, DialogResult = DialogResult.No };
            si = new Button { Name = "btnSi", Text = textoSi, DialogResult = DialogResult.Yes };
            no.SetBounds(32, 236, 186, 52);
            si.SetBounds(242, 236, 186, 52);
            Controls.Add(no); Controls.Add(si);
            Tema.Boton(no, false);
            Tema.Boton(si, true);
            no.Font = si.Font = Tema.FuenteBoton;
            AcceptButton = si; CancelButton = no;
            Shown += (s, e) => si.Focus();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(Tema.Tarjeta);
            Marca.Dibujar(g, Width / 2f, 72, 72, 0);
            TextRenderer.DrawText(g, titulo, Tema.FuenteTitulo, new Rectangle(24, 118, Width - 48, 44), Tema.Texto,
                                  TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
            TextRenderer.DrawText(g, mensaje, Tema.Fuente, new Rectangle(32, 164, Width - 64, 52), Tema.TextoSuave,
                                  TextFormatFlags.HorizontalCenter | TextFormatFlags.WordBreak);
            using (var l = new Pen(Tema.Linea))
            using (var p = Forma.Continua(new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f), Tema.RadioTarjeta))
                g.DrawPath(l, p);
        }

        /// <summary>true si eligió <paramref name="textoSi"/>.</summary>
        public static bool Mostrar(Form dueno, string titulo, string mensaje, string textoSi, string textoNo = "Quedarme", bool peligro = false)
        {
            dueno = dueno?.TopLevelControl as Form ?? dueno;
            using (var velo = new Form
            {
                FormBorderStyle = FormBorderStyle.None, ShowInTaskbar = false, StartPosition = FormStartPosition.Manual,
                BackColor = Color.Black, Opacity = 0, Bounds = dueno != null ? dueno.RectangleToScreen(dueno.ClientRectangle) : Screen.PrimaryScreen.Bounds,
            })
            using (var p = new Pregunta(titulo, mensaje, textoSi, textoNo, peligro))
            {
                if (dueno != null) velo.Show(dueno);
                velo.Click += (s, e) => p.DialogResult = DialogResult.No;   // clic fuera = no
                var area = velo.Bounds;
                p.Location = new Point(area.X + (area.Width - p.Width) / 2, area.Y + (area.Height - p.Height) / 2);
                // Entra suave: el fondo se oscurece y la tarjeta aparece y sube 10 px
                p.Opacity = 0;
                int y = p.Top;
                p.Shown += (s, e) => Animacion.Ejecutar(180, Animacion.Salida, k =>
                {
                    if (velo.IsDisposed || p.IsDisposed) return;
                    velo.Opacity = 0.32 * k;
                    p.Opacity = k;
                    p.Top = y + (int)Math.Round(10 * (1 - k));
                });
                bool r = p.ShowDialog(velo.Visible ? (IWin32Window)velo : dueno) == DialogResult.Yes;
                velo.Hide();
                dueno?.Activate();
                return r;
            }
        }
    }
}
