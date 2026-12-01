using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Reflection;
using System.Windows.Forms;

namespace TecnoStore.Utils
{
    /// <summary>
    /// El ícono de TecnoStore (bolsa de mandado, ver scripts/generar_icono.py) y
    /// sus dos animaciones: girar mientras arranca y despedirse al cerrar.
    /// </summary>
    public static class Marca
    {
        private static Icon icono;
        private static Bitmap imagen;

        /// <summary>Ícono de las ventanas (va incrustado en el .exe).</summary>
        public static Icon Icono
        {
            get
            {
                if (icono != null) return icono;
                try
                {
                    using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("TecnoStore.ico"))
                        if (s != null) icono = new Icon(s);
                }
                catch (ArgumentException) { /* sin ícono: Windows pone el genérico */ }
                return icono;
            }
        }

        /// <summary>El ícono en grande (256 px) para dibujarlo animado.</summary>
        public static Bitmap Imagen
        {
            get
            {
                if (imagen != null) return imagen;
                try
                {
                    using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("TecnoStore.png"))
                        if (s != null) imagen = new Bitmap(s);
                }
                catch (ArgumentException) { }
                return imagen;
            }
        }

        /// <summary>Dibuja el ícono centrado en (cx, cy), girado y a escala.</summary>
        public static void Dibujar(Graphics g, float cx, float cy, float lado, float grados, float opacidad = 1f)
        {
            var img = Imagen;
            if (img == null || lado < 1) return;
            var estado = g.Save();
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.TranslateTransform(cx, cy);
            g.RotateTransform(grados);
            if (opacidad >= 1f) g.DrawImage(img, -lado / 2, -lado / 2, lado, lado);
            else
                using (var atrib = new System.Drawing.Imaging.ImageAttributes())
                {
                    atrib.SetColorMatrix(new System.Drawing.Imaging.ColorMatrix { Matrix33 = Math.Max(0, opacidad) });
                    g.DrawImage(img, new[] { new PointF(-lado / 2, -lado / 2), new PointF(lado / 2, -lado / 2), new PointF(-lado / 2, lado / 2) },
                                new RectangleF(0, 0, img.Width, img.Height), GraphicsUnit.Pixel, atrib);
                }
            g.Restore(estado);
        }

        /// <summary>
        /// Despedida: la ventana se aclara, el ícono aparece y da dos vueltas
        /// mientras se encoge, y la ventana se desvanece. Después llama a <paramref name="fin"/>.
        /// Si Windows tiene apagados los efectos visuales, cierra de inmediato.
        /// </summary>
        public static void Despedir(Form f, Action fin)
        {
            if (!Animacion.Activas || f.WindowState == FormWindowState.Minimized) { fin(); return; }
            f.Refresh();   // que la pregunta que se acaba de cerrar no salga en la foto
            Bitmap foto = null;
            try
            {
                foto = new Bitmap(Math.Max(1, f.ClientSize.Width), Math.Max(1, f.ClientSize.Height));
                using (var g = Graphics.FromImage(foto))
                    g.CopyFromScreen(f.PointToScreen(Point.Empty), Point.Empty, f.ClientSize);
            }
            catch (Exception) { foto?.Dispose(); foto = null; }

            double t = 0;
            // Cubre toda la ventana (sin Dock: con Dock se acomodaría entre el menú y el encabezado)
            var lienzo = new Lienzo { Bounds = f.ClientRectangle, Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right };
            lienzo.Pintar = g =>
            {
                var r = lienzo.ClientRectangle;
                if (foto != null) g.DrawImageUnscaled(foto, 0, 0); else g.Clear(Tema.Fondo);
                // 1) la ventana se aclara
                double velo = Math.Min(1, t / 0.35);
                using (var b = new SolidBrush(Color.FromArgb((int)(240 * Animacion.Salida(velo)), Tema.Tarjeta))) g.FillRectangle(b, r);
                // 2) el ícono entra con resorte, gira dos vueltas y se encoge al final
                double entra = Animacion.Resorte(Math.Min(1, t / 0.4));
                double sale = t < 0.72 ? 1 : 1 - Animacion.Salida((t - 0.72) / 0.28);
                float lado = (float)(150 * entra * sale);
                float grados = (float)(720 * Suave(t));
                Dibujar(g, r.Width / 2f, r.Height / 2f - 20, lado, grados);
                // 3) el texto aparece abajo
                int alfa = (int)(255 * Math.Min(1, Math.Max(0, (t - 0.25) / 0.25)) * sale);
                TextRenderer.DrawText(g, "¡Hasta pronto!", Tema.FuenteSubtitulo, new Rectangle(0, r.Height / 2 + 74, r.Width, 40),
                                      Color.FromArgb(alfa, Tema.Texto), Tema.Tarjeta, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            };
            f.Controls.Add(lienzo);
            lienzo.BringToFront();
            Animacion.Ejecutar(1150, p => p, p =>
            {
                t = p;
                if (t > 0.78 && !f.IsDisposed) f.Opacity = Math.Max(0, 1 - (t - 0.78) / 0.22);
                lienzo.Invalidate();
            }, () =>
            {
                var vieja = foto; foto = null;   // que ya no se pinte con una imagen liberada
                vieja?.Dispose();
                fin();
            });
        }

        private static double Suave(double t) => t < 0.5 ? 4 * t * t * t : 1 - Math.Pow(-2 * t + 2, 3) / 2;   // entra y sale suave

        /// <summary>Control que se dibuja con una función (sin parpadeo).</summary>
        public class Lienzo : Control
        {
            public Action<Graphics> Pintar;
            public Lienzo()
            {
                SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            }
            protected override void OnPaint(PaintEventArgs e) { Pintar?.Invoke(e.Graphics); }
        }
    }
}
