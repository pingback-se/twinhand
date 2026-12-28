using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace Twinhand
{
    // Rutan uppe till vänster som syns hela tiden medan Twinhand spelar in, spelar upp eller är pausat.
    // Tar aldrig fokus, och klick går rakt igenom den till det som ligger under (även under inspelning).
    public class Ruta : Form
    {
        string rubrik = "", rad = "", tangenter = "";
        Color farg = Color.White;
        Rectangle yta;
        readonly Font stor = new Font("Segoe UI Semibold", 11.5f), liten = new Font("Segoe UI", 9f);

        public Ruta()
        {
            FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; TopMost = true;
            StartPosition = FormStartPosition.Manual; BackColor = Color.FromArgb(24, 20, 18); DoubleBuffered = true; Opacity = 0.92;
            Text = Sprak.Namn;
        }

        protected override bool ShowWithoutActivation { get { return true; } }
        protected override CreateParams CreateParams
        {
            get
            {
                var p = base.CreateParams;
                p.ExStyle |= Win32.WS_EX_TOPMOST | Win32.WS_EX_TOOLWINDOW | Win32.WS_EX_NOACTIVATE | Win32.WS_EX_TRANSPARENT | Win32.WS_EX_LAYERED;
                return p;
            }
        }

        // Välj skärm (den där muspekaren är) när något börjar. Sedan ligger rutan kvar där.
        public void ValjSkarm() { yta = Screen.FromPoint(Cursor.Position).WorkingArea; }

        public void Visa(string rubrik, string rad, string tangenter, Color farg)
        {
            if (Visible && rubrik == this.rubrik && rad == this.rad && tangenter == this.tangenter) return;
            this.rubrik = rubrik; this.rad = rad; this.tangenter = tangenter; this.farg = farg;
            if (yta.IsEmpty) ValjSkarm();
            var a = TextRenderer.MeasureText(rubrik, stor); var b = TextRenderer.MeasureText(rad, liten); var c = TextRenderer.MeasureText(tangenter, liten);
            // Bredden växer vid behov men krymper inte medan rutan syns, annars hoppar den när siffrorna ändras.
            int bredd = Math.Max(Math.Max(a.Width, b.Width), c.Width) + 34; if (Visible) bredd = Math.Max(bredd, Width);
            var ny = new Rectangle(yta.Left + 12, yta.Top + 12, bredd, a.Height + b.Height + c.Height + 22);
            if (Bounds != ny || Region == null)
            {
                Bounds = ny;
                var gammal = Region;
                using (var p = Osd.Rundad(new Rectangle(0, 0, ny.Width, ny.Height), 10)) Region = new Region(p);
                if (gammal != null) gammal.Dispose();
            }
            if (!Visible)
            {
                Show(); Bounds = ny;
                Win32.SetWindowPos(Handle, Win32.HWND_TOPMOST, 0, 0, 0, 0, Win32.SWP_NOMOVE | Win32.SWP_NOSIZE | Win32.SWP_NOACTIVATE);
            }
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var b = new SolidBrush(farg)) g.FillRectangle(b, 0, 0, 5, Height);
            int y = 9;
            TextRenderer.DrawText(g, rubrik, stor, new Point(14, y), farg); y += TextRenderer.MeasureText(rubrik, stor).Height + 1;
            TextRenderer.DrawText(g, rad, liten, new Point(15, y), Color.FromArgb(250, 240, 230)); y += TextRenderer.MeasureText(rad, liten).Height + 1;
            TextRenderer.DrawText(g, tangenter, liten, new Point(15, y), Color.FromArgb(186, 170, 156));
        }
    }

    // Programmets egna inställningar (inte makrots): en rad per inställning i %APPDATA%\pingback\Twinhand\installningar.txt.
    public static class Installningar
    {
        static string Fil { get { return System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "pingback", Sprak.Namn, "installningar.txt"); } }

        public static bool VisaRuta
        {
            get { try { return !System.IO.File.Exists(Fil) || Array.IndexOf(System.IO.File.ReadAllLines(Fil), "ruta=0") < 0; } catch { return true; } }
            set
            {
                try { System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(Fil)); System.IO.File.WriteAllLines(Fil, new[] { "ruta=" + (value ? "1" : "0") }); }
                catch { } // går det inte att spara gäller valet tills programmet stängs
            }
        }
    }
}
