using System;
using System.Drawing;
using System.Windows.Forms;

namespace Twinhand
{
    // Fryst skärmbild där man klickar på en punkt. Ett förstoringsglas visar punkten och dess färg. Esc avbryter.
    public class ValjPunkt : Form
    {
        const int Ruta = 11, Zoom = 11, Bredd = Ruta * Zoom, Hojd = Bredd + 26;
        readonly Bitmap foto; Point mus; Rectangle glas;

        ValjPunkt(Bitmap b)
        {
            foto = b;
            FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; TopMost = true; StartPosition = FormStartPosition.Manual; AutoScaleMode = AutoScaleMode.None;
            DoubleBuffered = true; Cursor = Cursors.Cross; KeyPreview = true; Bounds = Skarm.Hela; Text = Sprak.Namn;
            KeyDown += (s, e) => { if (e.KeyCode == Keys.Escape) DialogResult = DialogResult.Cancel; };
            Shown += delegate { Bounds = Skarm.Hela; Win32.LaggForst(Handle); TopMost = true; Folj(PointToClient(Cursor.Position)); };
        }

        // Returnerar false om man avbryter. Färgen kommer ur den frysta bilden, alltså innan musen kunde ändra den.
        public static bool Valj(out Point plats, out int farg)
        {
            plats = Point.Empty; farg = 0; var hela = Skarm.Hela;
            using (var foto = Skarm.Fota(hela)) using (var f = new ValjPunkt(foto))
            {
                if (f.ShowDialog() != DialogResult.OK) return false;
                var p = f.mus; plats = new Point(hela.X + p.X, hela.Y + p.Y); farg = foto.GetPixel(p.X, p.Y).ToArgb() & 0xFFFFFF;
                return true;
            }
        }

        void Folj(Point p)
        {
            Invalidate(glas);
            mus = new Point(Math.Max(0, Math.Min(foto.Width - 1, p.X)), Math.Max(0, Math.Min(foto.Height - 1, p.Y)));
            glas = new Rectangle(mus.X + 22 + Bredd > foto.Width ? mus.X - 22 - Bredd : mus.X + 22, mus.Y + 22 + Hojd > foto.Height ? mus.Y - 22 - Hojd : mus.Y + 22, Bredd + 1, Hojd + 1);
            Invalidate(glas);
        }

        protected override void OnMouseMove(MouseEventArgs e) { Folj(e.Location); }
        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Right) DialogResult = DialogResult.Cancel;
            else if (e.Button == MouseButtons.Left) { Folj(e.Location); DialogResult = DialogResult.OK; }
        }
        protected override void OnPaintBackground(PaintEventArgs e) { }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; g.DrawImage(foto, e.ClipRectangle, e.ClipRectangle, GraphicsUnit.Pixel);
            using (var bak = new SolidBrush(Huvudfonster.Bg)) using (var ram = new Pen(Huvudfonster.Bärnsten)) using (var f = new Font("Segoe UI Semibold", 12f)) using (var liten = new Font("Segoe UI Semibold", 9.5f))
            {
                var sk = Screen.PrimaryScreen.Bounds; var rad = new Rectangle(sk.X - Left + sk.Width / 2 - 210, sk.Y - Top + 20, 420, 34);
                g.FillRectangle(bak, rad);
                TextRenderer.DrawText(g, Sprak.S("Klicka på färgen  ·  Esc avbryter", "Click the colour  ·  Esc cancels"), f, rad, Huvudfonster.Ink, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
                if (glas.IsEmpty) return;
                g.FillRectangle(bak, glas);
                for (int y = 0; y < Ruta; y++) for (int x = 0; x < Ruta; x++)
                {
                    int px = mus.X + x - Ruta / 2, py = mus.Y + y - Ruta / 2; if (px < 0 || py < 0 || px >= foto.Width || py >= foto.Height) continue;
                    using (var b = new SolidBrush(foto.GetPixel(px, py))) g.FillRectangle(b, glas.X + x * Zoom, glas.Y + y * Zoom, Zoom, Zoom);
                }
                g.DrawRectangle(ram, glas.X, glas.Y, Bredd, Hojd); g.DrawRectangle(ram, glas.X + Ruta / 2 * Zoom, glas.Y + Ruta / 2 * Zoom, Zoom, Zoom);
                TextRenderer.DrawText(g, Steg.FargNamn(foto.GetPixel(mus.X, mus.Y).ToArgb()), liten, new Rectangle(glas.X, glas.Y + Bredd, Bredd, 26), Huvudfonster.Ink, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            }
        }
    }

    // Inställningarna för "Vänta på färg" och "Om färg".
    public class FargDialog : StegDialog
    {
        readonly Steg s; readonly bool om; readonly Panel visa; readonly TextBox hex; readonly NumericUpDown x, y, tolerans, vanta; readonly CheckBox inte, annars; readonly ComboBox miss; readonly Label fonster, svar; readonly Knappen prova;

        public bool MedAnnars { get { return annars.Checked; } }

        public FargDialog(Steg steg, bool nytt) : base(steg.Typ == StegTyp.OmFarg ? Sprak.S("Om färg", "If colour") : Sprak.S("Vänta på färg", "Wait for colour"), 420)
        {
            s = steg; om = s.Typ == StegTyp.OmFarg;
            Text2(om ? Sprak.S("Stegen mellan OM och SLUT OM körs bara om punkten på skärmen har färgen.", "The steps between IF and END IF only run if the point on the screen has the colour.")
                     : Sprak.S("Makrot väntar tills punkten på skärmen har färgen och går sedan vidare.", "The macro waits until the point on the screen has the colour, then goes on."), 18, 14, 484);

            visa = new Panel { Location = new Point(18, 46), Size = new Size(160, 60), BorderStyle = BorderStyle.FixedSingle }; Controls.Add(visa);
            Knapp2(Sprak.S("Välj på skärmen…", "Pick on the screen…"), 192, 46, 160, delegate { Valj(); });
            fonster = Text2("", 192, 88, 310);
            Text2(Sprak.S("Färg", "Colour"), 18, 121, 170); hex = Falt(192, 118, 78, Steg.FargNamn(s.Farg));
            Text2(Sprak.S("Plats (X, Y)", "Position (X, Y)"), 18, 153, 170); x = Tal(192, 150, 100000, 0, s.X, -100000); y = Tal(278, 150, 100000, 0, s.Y, -100000);
            Text2(Sprak.S("Tillåten färgskillnad", "Allowed colour difference"), 18, 185, 170); tolerans = Tal(192, 182, 100, 0, s.Tolerans); Text2(Sprak.S("0 = måste vara exakt lika", "0 = must be identical"), 278, 185, 230);
            Text2(Sprak.S("Vänta högst", "Wait at most"), 18, 217, 170); vanta = Tal(192, 214, 86400, 1, (decimal)(s.VantaMax / 1000.0)); Text2(Sprak.S("sekunder", "seconds"), 278, 217, 200);
            inte = Kryss(Sprak.S("Gäller när punkten INTE har färgen", "Applies when the point does NOT have the colour"), 192, 247, s.Inte);
            Text2(Sprak.S("Om det inte händer", "If it does not happen"), 18, 283, 170).Visible = !om;
            miss = Val(192, 280, s.StoppaOmMiss ? 0 : 1, Sprak.S("Stoppa makrot", "Stop the macro"), Sprak.S("Fortsätt ändå", "Go on anyway")); miss.Visible = !om;
            annars = Kryss(Sprak.S("Lägg också till ANNARS, för det som ska göras i motsatt fall", "Also add ELSE, for what to do otherwise"), 18, 330, false); annars.Visible = om && nytt;

            prova = Knapp2(Sprak.S("Prova nu", "Test now"), 18, 370, 100, delegate { Prova(); });
            svar = Text2("", 126, 370, 172, 40); svar.ForeColor = Huvudfonster.Bärnsten;
            OkAvbryt(370);
            hex.TextChanged += delegate { VisaFarg(); };
            FormClosing += (o, e) => { if (DialogResult == DialogResult.OK) Las(); };
            VisaFarg(); VisaFonster(); if (nytt) ok.Enabled = prova.Enabled = false; // först måste man ha valt en punkt
        }

        void VisaFarg() { int f; bool gar = Steg.LasFarg(hex.Text, out f); if (gar) visa.BackColor = Color.FromArgb(f | unchecked((int)0xFF000000)); ok.Enabled = prova.Enabled = gar; }
        void VisaFonster() { fonster.Text = s.HarFonster ? Sprak.S("Följer ", "Follows ") + (s.FTitel.Length > 38 ? s.FTitel.Substring(0, 38) + "…" : s.FTitel) : ""; }

        void Valj()
        {
            UtanFonster(() =>
            {
                Point p; int f; if (!ValjPunkt.Valj(out p, out f)) return;
                hex.Text = Steg.FargNamn(f); x.Value = s.X = p.X; y.Value = s.Y = p.Y;
                s.KopplaFonster(Fonster.Under(p.X, p.Y, (uint)System.Diagnostics.Process.GetCurrentProcess().Id));
                VisaFarg(); VisaFonster(); svar.Text = "";
            }, svar);
        }

        void Prova()
        {
            UtanFonster(() =>
            {
                Las(); int nu; var u = new Uppspelare(); bool lika = u.FargNu(s, true, out nu);
                svar.Text = nu < 0 ? Sprak.S("Punkten ligger utanför skärmen", "The point is outside the screen") : (lika ? Sprak.S("Ja, färgen är ", "Yes, the colour is ") : Sprak.S("Nej, färgen är ", "No, the colour is ")) + Steg.FargNamn(nu);
            }, svar);
        }

        void Las()
        {
            int f; if (Steg.LasFarg(hex.Text, out f)) s.Farg = f;
            s.RelX += (int)x.Value - s.X; s.RelY += (int)y.Value - s.Y; s.X = (int)x.Value; s.Y = (int)y.Value;
            s.Tolerans = (int)tolerans.Value; s.VantaMax = (int)(vanta.Value * 1000); s.Inte = inte.Checked; s.StoppaOmMiss = miss.SelectedIndex == 0;
        }
    }

    // Kör ett annat sparat makro.
    public class MakroDialog : StegDialog
    {
        public MakroDialog(Steg s, string mapp) : base(Sprak.S("Kör ett annat makro", "Run another macro"), 236)
        {
            Text2(Sprak.S("Vilket makro?", "Which macro?"), 18, 14, 484);
            var fil = Falt(18, 38, 372, s.Text);
            Knapp2(Sprak.S("Bläddra…", "Browse…"), 402, 32, 100, delegate
            {
                using (var d = new OpenFileDialog { Filter = Sprak.Namn + " (*" + Sprak.Filandelse + ")|*" + Sprak.Filandelse, InitialDirectory = mapp ?? "" }) if (d.ShowDialog(this) == DialogResult.OK) fil.Text = d.FileName;
            });
            Text2(Sprak.S("Kör det", "Run it"), 18, 81, 60); var antal = Tal(84, 78, 99999, 0, s.Antal, 1); Text2(Sprak.S("gånger", "times"), 170, 81, 200);
            Text2(Sprak.S("Makrot körs i sin egen hastighet. Dess eget antal upprepningar används inte. Ändrar du filen gäller ändringen nästa gång du spelar upp.", "The macro runs at its own speed. Its own number of repeats is not used. Changes to the file apply the next time you play."), 18, 114, 484, 56);
            OkAvbryt(186);
            Action visa = () => ok.Enabled = fil.Text.Trim().Trim('"').Length > 0; fil.TextChanged += delegate { visa(); }; visa();
            FormClosing += (o, e) => { if (DialogResult == DialogResult.OK) { s.Text = fil.Text.Trim().Trim('"'); s.Antal = (int)antal.Value; } };
        }
    }
}
