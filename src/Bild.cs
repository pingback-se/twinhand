using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace Twinhand
{
    // Bilden som ett steg letar efter. Ändras aldrig när den väl är skapad, så den kan delas mellan trådar.
    public class BildMall
    {
        public readonly byte[] Png; public readonly int W, H;
        internal readonly int[] Px;
        internal readonly int[] Prov;     // bildpunkterna som jämförs först: de ovanligaste färgerna, så att fel platser faller bort direkt
        public readonly bool Enfargad;
        Bitmap visning;                   // bara för fönstret

        public BildMall(byte[] png)
        {
            Png = png;
            using (var ms = new MemoryStream(png)) using (var b = new Bitmap(ms)) { W = b.Width; H = b.Height; Px = Skarm.Punkter(b, null); }
            var antal = new Dictionary<int, int>();
            foreach (var p in Px) { int n; antal.TryGetValue(p, out n); antal[p] = n + 1; }
            Enfargad = antal.Count < 2;
            var ordning = Enumerable.Range(0, Px.Length).OrderBy(i => antal[Px[i]]).ThenBy(i => (i * 7919L) % Px.Length).ToArray();
            Prov = ordning.Take(12).ToArray();
        }

        public static BildMall FranBitmap(Bitmap b) { using (var ms = new MemoryStream()) { b.Save(ms, ImageFormat.Png); return new BildMall(ms.ToArray()); } }
        public static BildMall FranSkarm(Rectangle r) { using (var b = Skarm.Fota(r)) return FranBitmap(b); }

        public Bitmap Visning { get { if (visning == null) using (var ms = new MemoryStream(Png)) using (var b = new Bitmap(ms)) visning = new Bitmap(b); return visning; } }

        // Letar uppifrån och ned. Varje färgkanal får skilja högst tolerans (0 = exakt lika).
        public bool Hitta(int[] hav, int hw, int hh, int tolerans, out int fx, out int fy)
        {
            fx = fy = 0; if (W > hw || H > hh) return false;
            var off = Prov.Select(i => (i / W) * hw + i % W).ToArray(); var farg = Prov.Select(i => Px[i]).ToArray();
            int o0 = off[0], f0 = farg[0];
            for (int y = 0; y <= hh - H; y++)
            {
                int rad = y * hw;
                for (int x = 0; x <= hw - W; x++)
                {
                    int bas = rad + x;
                    if (tolerans == 0 ? hav[bas + o0] != f0 : !Lika(hav[bas + o0], f0, tolerans)) continue;
                    bool ok = true;
                    for (int k = 1; k < off.Length && ok; k++) ok = Lika(hav[bas + off[k]], farg[k], tolerans);
                    for (int r = 0; r < H && ok; r++)
                    {
                        int a = bas + r * hw, b = r * W;
                        for (int c = 0; c < W; c++) if (!Lika(hav[a + c], Px[b + c], tolerans)) { ok = false; break; }
                    }
                    if (ok) { fx = x; fy = y; return true; }
                }
            }
            return false;
        }

        static bool Lika(int a, int b, int t)
        {
            if (a == b) return true; if (t == 0) return false;
            int r = ((a >> 16) & 255) - ((b >> 16) & 255), g = ((a >> 8) & 255) - ((b >> 8) & 255), bl = (a & 255) - (b & 255);
            return r <= t && r >= -t && g <= t && g >= -t && bl <= t && bl >= -t;
        }
    }

    // Läser skärmen. En instans per uppspelning, så att minnet återanvänds mellan sökningarna.
    public class Skarm : IDisposable
    {
        Bitmap bitmap; int[] px;

        public static Rectangle Hela { get { return SystemInformation.VirtualScreen; } }

        public static Bitmap Fota(Rectangle r)
        {
            var b = new Bitmap(r.Width, r.Height, PixelFormat.Format32bppRgb);
            try { Las(b, r); return b; } catch { b.Dispose(); throw; }
        }

        static void Las(Bitmap b, Rectangle r)
        {
            try { using (var g = Graphics.FromImage(b)) g.CopyFromScreen(r.Location, Point.Empty, r.Size); }
            catch (System.ComponentModel.Win32Exception) { throw new InvalidOperationException(Sprak.S("Det går inte att läsa skärmen just nu. Är datorn låst?", "The screen cannot be read right now. Is the computer locked?")); }
        }

        internal static int[] Punkter(Bitmap b, int[] ut)
        {
            var d = b.LockBits(new Rectangle(0, 0, b.Width, b.Height), ImageLockMode.ReadOnly, PixelFormat.Format32bppRgb);
            try
            {
                if (ut == null || ut.Length != b.Width * b.Height) ut = new int[b.Width * b.Height];
                Marshal.Copy(d.Scan0, ut, 0, ut.Length); // 32 bitar per punkt: raderna ligger alltid tätt
            }
            finally { b.UnlockBits(d); }
            for (int i = 0; i < ut.Length; i++) ut[i] &= 0xFFFFFF;
            return ut;
        }

        // Var på skärmen bilden finns, eller null.
        public Rectangle? Hitta(BildMall m, int tolerans, Rectangle omrade)
        {
            var r = omrade.IsEmpty ? Hela : Rectangle.Intersect(omrade, Hela);
            if (r.Width < m.W || r.Height < m.H) return null;
            if (bitmap == null || bitmap.Size != r.Size) { if (bitmap != null) bitmap.Dispose(); bitmap = new Bitmap(r.Width, r.Height, PixelFormat.Format32bppRgb); }
            Las(bitmap, r); px = Punkter(bitmap, px);
            int x, y;
            return m.Hitta(px, r.Width, r.Height, tolerans, out x, out y) ? new Rectangle(r.X + x, r.Y + y, m.W, m.H) : (Rectangle?)null;
        }

        public void Dispose() { if (bitmap != null) bitmap.Dispose(); bitmap = null; }
    }

    // Fryst skärmbild där man drar en ruta. Esc avbryter.
    public class ValjOmrade : Form
    {
        readonly Bitmap foto, mork; Point start; Rectangle vald; bool drar;

        ValjOmrade(Bitmap b)
        {
            foto = b; mork = new Bitmap(b);
            using (var g = Graphics.FromImage(mork)) using (var s = new SolidBrush(Color.FromArgb(120, 10, 8, 6))) g.FillRectangle(s, 0, 0, b.Width, b.Height);
            FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; TopMost = true; StartPosition = FormStartPosition.Manual; AutoScaleMode = AutoScaleMode.None;
            DoubleBuffered = true; Cursor = Cursors.Cross; KeyPreview = true; Bounds = Skarm.Hela; Text = Sprak.Namn;
            KeyDown += (s, e) => { if (e.KeyCode == Keys.Escape) DialogResult = DialogResult.Cancel; };
            Shown += delegate { Bounds = Skarm.Hela; Win32.LaggForst(Handle); TopMost = true; };
        }

        // Returnerar false om man avbryter. Bilden är utklippet ur den frysta skärmen.
        public static bool Valj(out Rectangle plats, out Bitmap bild)
        {
            plats = Rectangle.Empty; bild = null;
            var hela = Skarm.Hela;
            using (var foto = Skarm.Fota(hela)) using (var f = new ValjOmrade(foto))
            {
                if (f.ShowDialog() != DialogResult.OK) return false;
                var v = f.vald; bild = foto.Clone(v, PixelFormat.Format32bppRgb);
                plats = new Rectangle(hela.X + v.X, hela.Y + v.Y, v.Width, v.Height);
                return true;
            }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Right) { DialogResult = DialogResult.Cancel; return; }
            if (e.Button == MouseButtons.Left) { drar = true; start = e.Location; vald = Rectangle.Empty; }
        }
        protected override void OnMouseMove(MouseEventArgs e)
        {
            if (!drar) return;
            var fore = vald;
            vald = Rectangle.Intersect(Rectangle.FromLTRB(Math.Min(start.X, e.X), Math.Min(start.Y, e.Y), Math.Max(start.X, e.X), Math.Max(start.Y, e.Y)), new Rectangle(Point.Empty, foto.Size));
            foreach (var r in new[] { fore, vald }) Invalidate(Rectangle.Inflate(r, 3, 3));
        }
        protected override void OnMouseUp(MouseEventArgs e)
        {
            if (!drar || e.Button != MouseButtons.Left) return;
            OnMouseMove(e); drar = false;
            if (vald.Width >= 4 && vald.Height >= 4) DialogResult = DialogResult.OK; else { vald = Rectangle.Empty; Invalidate(); }
        }
        protected override void OnPaintBackground(PaintEventArgs e) { }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; g.CompositingMode = CompositingMode.SourceCopy;
            g.DrawImage(mork, e.ClipRectangle, e.ClipRectangle, GraphicsUnit.Pixel);
            if (!vald.IsEmpty)
            {
                g.DrawImage(foto, vald, vald, GraphicsUnit.Pixel);
                using (var p = new Pen(Huvudfonster.Bärnsten, 2)) g.DrawRectangle(p, vald.X - 1, vald.Y - 1, vald.Width + 1, vald.Height + 1);
            }
            g.CompositingMode = CompositingMode.SourceOver;
            var sk = Screen.PrimaryScreen.Bounds;
            var rad = new Rectangle(sk.X - Left, sk.Y - Top + 24, sk.Width, 34);
            using (var f = new Font("Segoe UI Semibold", 12f)) TextRenderer.DrawText(g, Sprak.S("Dra en ruta med musen  ·  Esc avbryter", "Drag a box with the mouse  ·  Esc cancels"), f, rad, Huvudfonster.Ink, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        }
        protected override void Dispose(bool d) { if (d) mork.Dispose(); base.Dispose(d); }
    }

    // Ram runt träffen när man provar en bild.
    class Traffram : Form
    {
        public Traffram(Rectangle r)
        {
            r.Inflate(5, 5);
            FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; TopMost = true; StartPosition = FormStartPosition.Manual; AutoScaleMode = AutoScaleMode.None; BackColor = Huvudfonster.Rod; Bounds = r;
            Shown += delegate { Bounds = r; };
            var reg = new Region(new Rectangle(0, 0, r.Width, r.Height)); reg.Exclude(new Rectangle(4, 4, r.Width - 8, r.Height - 8)); Region = reg;
        }
        protected override bool ShowWithoutActivation { get { return true; } }
        protected override CreateParams CreateParams { get { var p = base.CreateParams; p.ExStyle |= Win32.WS_EX_TOOLWINDOW | Win32.WS_EX_NOACTIVATE | Win32.WS_EX_TRANSPARENT | Win32.WS_EX_LAYERED; return p; } }
    }

    // Inställningarna för "Hitta bild" och "Om bild finns".
    public class BildDialog : Form
    {
        readonly Steg s; readonly bool om;
        readonly PictureBox visa; readonly NumericUpDown tolerans, vanta; readonly ComboBox mus, miss; readonly CheckBox inte, annars;
        readonly RadioButton hela, del; readonly Label omradetext, svar; readonly Knappen ok, prova, valjDel;
        BildMall mall; Rectangle omrade;

        public bool MedAnnars { get { return annars.Checked; } }

        public BildDialog(Steg steg, bool nytt)
        {
            s = steg; om = s.Typ == StegTyp.OmBild; mall = s.Bild; omrade = s.Omrade;
            Text = om ? Sprak.S("Om bild finns", "If image is found") : Sprak.S("Hitta bild på skärmen", "Find image on the screen");
            FormBorderStyle = FormBorderStyle.FixedDialog; MaximizeBox = MinimizeBox = ShowInTaskbar = false; StartPosition = FormStartPosition.CenterParent;
            BackColor = Huvudfonster.Bg; ForeColor = Huvudfonster.Ink; Font = new Font("Segoe UI", 9.5f);
            AutoScaleMode = AutoScaleMode.Dpi; AutoScaleDimensions = new SizeF(96, 96); ClientSize = new Size(520, 452);

            Text2(om ? Sprak.S("Stegen mellan OM och SLUT OM körs bara om bilden finns på skärmen.", "The steps between IF and END IF only run if the image is on the screen.")
                     : Sprak.S("Makrot väntar tills bilden syns på skärmen och går sedan vidare.", "The macro waits until the image is visible, then goes on."), 18, 14, 484);

            visa = new PictureBox { Location = new Point(18, 46), Size = new Size(160, 100), BackColor = Huvudfonster.Kort, BorderStyle = BorderStyle.FixedSingle };
            Controls.Add(visa);
            var valj = Knapp2(Sprak.S("Välj på skärmen…", "Pick on the screen…"), 192, 46, 160, delegate { ValjBild(); });
            Text2(Sprak.S("Dra en ruta runt det makrot ska leta efter, till exempel en knapp. En liten bild går snabbast. Bilden sparas i makrofilen.", "Drag a box around what the macro should look for, such as a button. A small image is fastest. The image is saved in the macro file."), 192, 88, 310, 58);

            Text2(Sprak.S("Tillåten färgskillnad", "Allowed colour difference"), 18, 163, 170);
            tolerans = Tal(192, 160, 100, 0, s.Tolerans); Text2(Sprak.S("0 = måste vara exakt lika", "0 = must be identical"), 278, 163, 230);
            Text2(Sprak.S("Vänta högst", "Wait at most"), 18, 195, 170);
            vanta = Tal(192, 192, 86400, 1, (decimal)(s.VantaMax / 1000.0)); Text2(Sprak.S("sekunder på bilden", "seconds for the image"), 278, 195, 230);

            inte = Kryss(Sprak.S("Gäller när bilden INTE finns på skärmen", "Applies when the image is NOT on the screen"), 192, 225, s.Inte);
            Text2(Sprak.S("Om den inte hittas", "If it is not found"), 18, 227, 170).Visible = !om;
            miss = Val(192, 224, s.StoppaOmMiss ? 0 : 1, Sprak.S("Stoppa makrot", "Stop the macro"), Sprak.S("Fortsätt ändå", "Go on anyway"));
            inte.Visible = om; miss.Visible = !om;

            Text2(Sprak.S("När bilden hittas", "When it is found"), 18, 261, 170);
            mus = Val(192, 258, (int)s.BildMus, Sprak.S("Rör inte musen", "Leave the mouse alone"), Sprak.S("Flytta musen dit", "Move the mouse there"), Sprak.S("Klicka på den", "Click it"), Sprak.S("Dubbelklicka på den", "Double-click it"), Sprak.S("Högerklicka på den", "Right-click it"));
            inte.CheckedChanged += delegate { mus.Enabled = !inte.Checked; }; mus.Enabled = !(om && s.Inte);

            Text2(Sprak.S("Leta", "Search"), 18, 295, 170);
            hela = Radio(Sprak.S("På hela skärmen", "The whole screen"), 192, 292, omrade.IsEmpty); del = Radio(Sprak.S("Bara i en del", "Only part of it"), 192, 319, !omrade.IsEmpty);
            valjDel = Knapp2(Sprak.S("Välj del…", "Pick area…"), 406, 312, 96, delegate { ValjDel(); });
            omradetext = Text2("", 192, 344, 210);
            hela.CheckedChanged += delegate { VisaOmrade(); };
            del.Click += delegate { if (omrade.IsEmpty) ValjDel(); };

            annars = Kryss(Sprak.S("Lägg också till ANNARS, för det som ska göras i motsatt fall", "Also add ELSE, for what to do otherwise"), 18, 366, false); annars.Visible = om && nytt;

            svar = Text2("", 126, 408, 172, 36); svar.ForeColor = Huvudfonster.Bärnsten;
            prova = Knapp2(Sprak.S("Prova nu", "Test now"), 18, 404, 100, delegate { Prova(); });
            ok = new Knappen("OK", Huvudfonster.Bärnsten, Color.FromArgb(30, 20, 10)) { Width = 96, Location = new Point(304, 404), DialogResult = DialogResult.OK };
            var avbryt = new Knappen(Sprak.S("Avbryt", "Cancel"), Huvudfonster.Kort, Huvudfonster.Ink) { Width = 96, Location = new Point(406, 404), DialogResult = DialogResult.Cancel };
            Controls.Add(ok); Controls.Add(avbryt); AcceptButton = ok; CancelButton = avbryt;
            FormClosing += (o, e) => { if (DialogResult == DialogResult.OK) Las(); };
            VisaBild(); VisaOmrade();
        }

        Label Text2(string t, int x, int y, int w, int h = 20) { var l = new Label { Text = t, Location = new Point(x, y), Size = new Size(w, h), ForeColor = Huvudfonster.Mjuk }; Controls.Add(l); return l; }
        Knappen Knapp2(string t, int x, int y, int w, EventHandler e) { var k = new Knappen(t, Huvudfonster.Kort, Huvudfonster.Ink) { Location = new Point(x, y), Width = w }; k.Click += e; Controls.Add(k); return k; }
        CheckBox Kryss(string t, int x, int y, bool p) { var c = new CheckBox { Text = t, Location = new Point(x, y), AutoSize = true, Checked = p }; Controls.Add(c); return c; }
        RadioButton Radio(string t, int x, int y, bool p) { var c = new RadioButton { Text = t, Location = new Point(x, y), AutoSize = true, Checked = p }; Controls.Add(c); return c; }
        NumericUpDown Tal(int x, int y, int max, int dec, decimal v)
        {
            var n = new NumericUpDown { Location = new Point(x, y), Width = 78, Maximum = max, DecimalPlaces = dec, Value = Math.Max(0, Math.Min(max, v)), BackColor = Huvudfonster.Kort, ForeColor = Huvudfonster.Ink, BorderStyle = BorderStyle.FixedSingle };
            Controls.Add(n); return n;
        }
        ComboBox Val(int x, int y, int vald, params string[] t)
        {
            var c = new ComboBox { Location = new Point(x, y), Width = 200, DropDownStyle = ComboBoxStyle.DropDownList, FlatStyle = FlatStyle.Flat, BackColor = Huvudfonster.Kort, ForeColor = Huvudfonster.Ink, DrawMode = DrawMode.OwnerDrawFixed };
            c.DrawItem += Huvudfonster.RitaVal; c.Items.AddRange(t); c.SelectedIndex = vald; Controls.Add(c); return c;
        }

        void VisaBild()
        {
            ok.Enabled = prova.Enabled = mall != null; if (mall == null) return;
            visa.Image = mall.Visning; visa.SizeMode = mall.W > visa.Width - 4 || mall.H > visa.Height - 4 ? PictureBoxSizeMode.Zoom : PictureBoxSizeMode.CenterImage;
            svar.Text = mall.Enfargad ? Sprak.S("Bara en färg – välj något med text eller ikon", "One colour only – pick something with text") : mall.W + " × " + mall.H + Sprak.S(" bildpunkter", " pixels");
        }

        void VisaOmrade()
        {
            valjDel.Enabled = del.Checked;
            omradetext.Text = del.Checked && !omrade.IsEmpty ? Sprak.S("Från ", "From ") + omrade.X + ", " + omrade.Y + "  ·  " + omrade.Width + " × " + omrade.Height : "";
        }

        // Gör Twinhands fönster osynliga medan skärmen läses, så att det som ligger bakom syns.
        void UtanFonster(Action a)
        {
            var fonster = Application.OpenForms.Cast<Form>().Where(f => f.Visible && (f == this || f == Owner)).ToArray();
            foreach (var f in fonster) f.Opacity = 0;
            try { Vanta(250); a(); }
            catch (Exception e) { svar.Text = e.Message; }
            finally { foreach (var f in fonster) f.Opacity = 1; Win32.LaggForst(Handle); }
        }
        static void Vanta(int ms) { var slut = DateTime.UtcNow.AddMilliseconds(ms); while (DateTime.UtcNow < slut) { Application.DoEvents(); Thread.Sleep(10); } }

        internal void ValjBild() { UtanFonster(() => { Rectangle r; Bitmap b; if (ValjOmrade.Valj(out r, out b)) using (b) mall = BildMall.FranBitmap(b); }); VisaBild(); }
        void ValjDel()
        {
            UtanFonster(() => { Rectangle r; Bitmap b; if (ValjOmrade.Valj(out r, out b)) { b.Dispose(); omrade = r; } });
            if (omrade.IsEmpty) hela.Checked = true;
            VisaOmrade();
        }

        internal string Prova()
        {
            string t = "";
            UtanFonster(() =>
            {
                Rectangle? r; var ur = System.Diagnostics.Stopwatch.StartNew();
                using (var sk = new Skarm()) r = sk.Hitta(mall, (int)tolerans.Value, del.Checked ? omrade : Rectangle.Empty);
                ur.Stop();
                t = r.HasValue ? Sprak.S("Hittades vid ", "Found at ") + r.Value.X + ", " + r.Value.Y + " (" + ur.ElapsedMilliseconds + " ms)" : Sprak.S("Hittades inte på skärmen", "Not found on the screen");
                if (r.HasValue) using (var ram = new Traffram(r.Value)) { ram.Show(); Vanta(1100); }
            });
            if (t != "") svar.Text = t;
            return svar.Text;
        }

        void Las()
        {
            s.Bild = mall; s.Tolerans = (int)tolerans.Value; s.VantaMax = (int)(vanta.Value * 1000); s.Inte = om && inte.Checked; s.StoppaOmMiss = miss.SelectedIndex == 0;
            s.BildMus = (BildMus)mus.SelectedIndex; s.Omrade = del.Checked ? omrade : Rectangle.Empty;
        }
    }
}
