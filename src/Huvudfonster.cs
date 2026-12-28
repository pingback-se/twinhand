using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace Twinhand
{
    public class Huvudfonster : Form
    {
        public static readonly Color Bg = Color.FromArgb(20, 17, 15), Kort = Color.FromArgb(33, 28, 25), Linje = Color.FromArgb(58, 50, 44),
            Ink = Color.FromArgb(250, 240, 230), Mjuk = Color.FromArgb(176, 160, 146), Rod = Color.FromArgb(255, 99, 72), Bärnsten = Color.FromArgb(255, 190, 80);

        readonly Inspelare inspelare = new Inspelare();
        readonly Uppspelare uppspelare = new Uppspelare();
        Snabbtangenter tangenter;
        readonly Vakt vakt;
        IntPtr fonsterVidPaus = IntPtr.Zero;
        readonly Ruta ruta = new Ruta();
        readonly Timer rutTimer = new Timer { Interval = 150 };
        bool visaRuta = Installningar.VisaRuta;
        ToolStripMenuItem rutaMeny;
        volatile int stegNu, varvNu;
        int inspelningStart;
        readonly NotifyIcon ikon = new NotifyIcon();

        Makrot makro = new Makrot();
        string fil;
        bool andrad;
        bool aterstallEfterSpel;

        Knappen inspelning, spela, spelaPil, stopp;
        ContextMenuStrip spelMeny, bildMeny, merMeny;
        Action efterSpel;       // körs när uppspelningen gått klart utan att stoppas
        bool laggSist;          // nästa inspelning läggs sist i listan
        NumericUpDown upprepa;
        ComboBox hastighet;
        CheckBox musrorelser, folj, rutval;
        DataGridView lista;
        Label status, tangentrad;

        static readonly double[] Hastigheter = { 0.25, 0.5, 1, 2, 4, 10 };

        public Huvudfonster()
        {
            Text = Sprak.Namn; BackColor = Bg; ForeColor = Ink; Font = new Font("Segoe UI", 9.5f);
            AutoScaleMode = AutoScaleMode.Dpi; AutoScaleDimensions = new SizeF(96, 96);
            StartPosition = FormStartPosition.Manual; KeyPreview = true;
            MinimumSize = new Size(888, 520); ClientSize = new Size(872, 640);
            try { Icon = Program.Ikon(); } catch { }

            Bygg();
            VisaMakro();

            ikon.Icon = Icon; ikon.Text = Sprak.Namn; ikon.Visible = true;
            ikon.MouseClick += (s, e) => { if (e.Button == MouseButtons.Left) VisaFonster(); };
            var meny = new ContextMenuStrip();
            meny.Items.Add(Sprak.S("Visa", "Show"), null, delegate { VisaFonster(); });
            meny.Items.Add(Sprak.S("Spela in / stoppa", "Record / stop"), null, delegate { VaxlaInspelning(); });
            meny.Items.Add(Sprak.S("Spela upp", "Play"), null, delegate { Spela(); });
            meny.Items.Add(Sprak.S("Stoppa", "Stop"), null, delegate { Stoppa(); });
            rutaMeny = new ToolStripMenuItem(Sprak.S("Visa rutan uppe till vänster", "Show the box at the top left")) { Checked = visaRuta };
            rutaMeny.Click += delegate { rutval.Checked = !rutval.Checked; };
            meny.Items.Add(rutaMeny);
            meny.Items.Add(new ToolStripSeparator());
            meny.Items.Add(Sprak.S("Avsluta", "Exit"), null, delegate { Close(); });
            ikon.ContextMenuStrip = meny;
            rutTimer.Tick += delegate { VisaFramsteg(stegNu, varvNu); UppdateraRuta(); };

            inspelare.Andrat += () => { if (inspelare.Antal % 25 == 1) BeginInvoke((Action)UppdateraIkon); };
            // Bara siffrorna sparas här, rutTimer visar dem. Ett anrop till fönstret per steg skulle låsa det i en snabb slinga, och då fungerar inte Ctrl+Q.
            uppspelare.Framsteg += (i, varv) => { stegNu = i; varvNu = varv; };
            vakt = new Vakt(uppspelare);
            vakt.MusRord += delegate { uppspelare.Pausa(); try { BeginInvoke((Action)VisaPaus); } catch { } };
            vakt.StoppTryckt += delegate
            {
                if (inspelare.Spelar) { inspelare.Fryst = true; try { BeginInvoke((Action)(() => { if (inspelare.Spelar) VaxlaInspelning(); })); } catch { } }
                else uppspelare.Stoppa();
            };
            uppspelare.Klar += (stoppad, fel) => { try { BeginInvoke((Action)(() => SpelKlart(stoppad, fel))); } catch { } };

            Load += delegate
            {
                var yta = Screen.FromPoint(Cursor.Position).WorkingArea;
                Height = Math.Min(Height, yta.Height - 20);
                Location = new Point(yta.Left + (yta.Width - Width) / 2, yta.Top + Math.Max(10, (yta.Height - Height) / 2));
                tangenter = new Snabbtangenter();
                tangenter.Registrera(Keys.R, "R", VaxlaInspelning);
                tangenter.Registrera(Keys.P, "P", Spela);
                tangenter.Registrera(Keys.S, "S", Stoppa);
                if (tangenter.Misslyckade.Count > 0)
                    status.Text = Sprak.S("Upptagna kortkommandon (används av ett annat program): ", "Shortcuts taken by another program: ") + Snabbtangenter.BasText + "+" + string.Join(", ", tangenter.Misslyckade);
            };
        }

        // ---------- gränssnittet ----------

        void Bygg()
        {
            var huvud = new Panel { Dock = DockStyle.Top, Height = 74, BackColor = Bg };
            huvud.Paint += (s, e) =>
            {
                var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias;
                try { g.DrawIcon(new Icon(Program.Ikon(), 48, 48), new Rectangle(20, 14, 46, 46)); } catch { }
                TextRenderer.DrawText(g, Sprak.Namn, new Font("Segoe UI Semibold", 17f), new Point(76, 12), Ink);
                TextRenderer.DrawText(g, Sprak.S("Spela in mus och tangentbord – spela upp hur många gånger du vill.", "Record mouse and keyboard – play it back as many times as you like."),
                    Font, new Point(78, 44), Mjuk);
            };

            var verktyg = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 58, Padding = new Padding(16, 8, 16, 0), BackColor = Bg, WrapContents = false };
            inspelning = new Knappen("●  " + Sprak.S("Spela in", "Record"), Rod, Color.White) { Width = 150 };
            spela = new Knappen("▶  " + Sprak.S("Spela upp", "Play"), Bärnsten, Color.FromArgb(30, 20, 10)) { Width = 130, Margin = new Padding(0) };
            spelaPil = new Knappen("▾", Bärnsten, Color.FromArgb(30, 20, 10)) { Width = 26, Margin = new Padding(1, 0, 8, 0), Padding = new Padding(0), AccessibleName = Sprak.S("Fler sätt att spela upp", "More ways to play") };
            ByggSpelMeny();
            spelaPil.Click += delegate { spelMeny.Show(spela, new Point(0, spela.Height + 2)); };
            stopp = new Knappen("■  " + Sprak.S("Stoppa", "Stop"), Kort, Ink) { Width = 120 };
            inspelning.Click += delegate { VaxlaInspelning(); };
            spela.Click += delegate { Spela(); };
            stopp.Click += delegate { Stoppa(); };
            var mellan = new Panel { Width = 20, Height = 1 };
            var ny = new Knappen(Sprak.S("Ny", "New"), Kort, Ink) { Width = 70 };
            var oppna = new Knappen(Sprak.S("Öppna…", "Open…"), Kort, Ink) { Width = 90 };
            var spara = new Knappen(Sprak.S("Spara", "Save"), Kort, Ink) { Width = 80 };
            ny.Click += delegate { if (FragaSpara()) { makro = new Makrot(); fil = null; andrad = false; VisaMakro(); } };
            oppna.Click += delegate { Oppna(); };
            spara.Click += delegate { Spara(false); };
            verktyg.Controls.AddRange(new Control[] { inspelning, spela, spelaPil, stopp, mellan, ny, oppna, spara });

            var val = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 44, Padding = new Padding(18, 10, 16, 0), BackColor = Bg, WrapContents = false };
            upprepa = new NumericUpDown { Minimum = 0, Maximum = 99999, Value = 1, Width = 70, BackColor = Kort, ForeColor = Ink, BorderStyle = BorderStyle.FixedSingle };
            upprepa.ValueChanged += delegate { makro.Upprepa = (int)upprepa.Value; andrad = true; UppdateraStatus(); };
            hastighet = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 80, BackColor = Kort, ForeColor = Ink, FlatStyle = FlatStyle.Flat, DrawMode = DrawMode.OwnerDrawFixed };
            hastighet.DrawItem += RitaVal;
            foreach (var h in Hastigheter) hastighet.Items.Add(h.ToString("0.##") + "×");
            hastighet.SelectedIndexChanged += delegate { makro.Hastighet = Hastigheter[Math.Max(0, hastighet.SelectedIndex)]; andrad = true; UppdateraStatus(); };
            musrorelser = new CheckBox { Text = Sprak.S("Spela in musrörelser", "Record mouse moves"), Checked = true, AutoSize = true, ForeColor = Ink, Margin = new Padding(18, 3, 0, 0) };
            musrorelser.CheckedChanged += delegate { inspelare.MedMusrorelser = musrorelser.Checked; };
            folj = new CheckBox { Text = Sprak.S("Klick följer fönstret", "Clicks follow the window"), Checked = true, AutoSize = true, ForeColor = Ink, Margin = new Padding(14, 3, 0, 0) };
            folj.CheckedChanged += delegate { makro.FoljFonster = folj.Checked; andrad = true; };
            rutval = new CheckBox { Text = Sprak.S("Visa ruta", "Show box"), Checked = visaRuta, AutoSize = true, ForeColor = Ink, Margin = new Padding(14, 3, 0, 0) };
            rutval.CheckedChanged += delegate { visaRuta = rutval.Checked; Installningar.VisaRuta = visaRuta; rutaMeny.Checked = visaRuta; UppdateraRuta(); };
            var tips = new ToolTip();
            tips.SetToolTip(rutval, Sprak.S("Rutan uppe till vänster som visar att Twinhand spelar in eller spelar upp.", "The box at the top left showing that Twinhand is recording or playing."));
            tips.SetToolTip(folj, Sprak.S("Har fönstret flyttats sedan inspelningen hamnar klicket ändå rätt i fönstret.", "If the window has moved since recording, the click still lands in the right place in it."));
            tips.SetToolTip(upprepa, Sprak.S("0 = om och om igen tills du stoppar", "0 = repeat until you stop"));
            val.Controls.AddRange(new Control[] { Etikett(Sprak.S("Upprepa", "Repeat")), upprepa, Etikett(Sprak.S("gånger   Hastighet", "times   Speed")), hastighet, musrorelser, folj, rutval });

            lista = new DataGridView
            {
                Dock = DockStyle.Fill, BackgroundColor = Kort, BorderStyle = BorderStyle.None, GridColor = Linje,
                RowHeadersVisible = false, AllowUserToAddRows = false, AllowUserToDeleteRows = false, AllowUserToResizeRows = false,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect, MultiSelect = true, EnableHeadersVisualStyles = false,
                ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing, ColumnHeadersHeight = 30, ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None,
                CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal, VirtualMode = true, EditMode = DataGridViewEditMode.EditOnKeystrokeOrF2
            };
            lista.DefaultCellStyle.BackColor = Kort; lista.DefaultCellStyle.ForeColor = Ink;
            lista.DefaultCellStyle.SelectionBackColor = Color.FromArgb(92, 52, 40); lista.DefaultCellStyle.SelectionForeColor = Color.White;
            lista.ColumnHeadersDefaultCellStyle.BackColor = Bg; lista.ColumnHeadersDefaultCellStyle.ForeColor = Mjuk;
            lista.ColumnHeadersDefaultCellStyle.SelectionBackColor = Bg;
            lista.RowTemplate.Height = 24;
            lista.Columns.Add(new DataGridViewTextBoxColumn { Name = "nr", HeaderText = "#", Width = 56, ReadOnly = true, SortMode = DataGridViewColumnSortMode.NotSortable });
            lista.Columns.Add(new DataGridViewTextBoxColumn { Name = "vanta", HeaderText = Sprak.S("Vänta (ms)", "Wait (ms)"), Width = 96, SortMode = DataGridViewColumnSortMode.NotSortable });
            lista.Columns.Add(new DataGridViewTextBoxColumn { Name = "steg", HeaderText = Sprak.S("Steg", "Step"), AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill, ReadOnly = true, SortMode = DataGridViewColumnSortMode.NotSortable });
            lista.Columns[0].DefaultCellStyle.ForeColor = Mjuk;
            lista.Columns[1].DefaultCellStyle.ForeColor = Bärnsten;
            lista.CellValueNeeded += (s, e) =>
            {
                if (e.RowIndex >= makro.Steg.Count) return;
                var st = makro.Steg[e.RowIndex];
                e.Value = e.ColumnIndex == 0 ? (object)(e.RowIndex + 1) : e.ColumnIndex == 1 ? (object)st.Fordrojning : new string(' ', 6 * makro.Indrag(e.RowIndex)) + st.Beskrivning();
            };
            lista.CellFormatting += (s, e) => { if (e.ColumnIndex == 2 && e.RowIndex >= 0 && e.RowIndex < makro.Steg.Count && makro.Steg[e.RowIndex].ArBlock) e.CellStyle.ForeColor = Bärnsten; };
            lista.CellPainting += (s, e) =>
            {
                if (e.ColumnIndex != 2 || e.RowIndex < 0 || e.RowIndex >= makro.Steg.Count) return;
                if (makro.Steg[e.RowIndex].ArFarg)
                {
                    e.Paint(e.CellBounds, DataGridViewPaintParts.All); int h = e.CellBounds.Height - 9; var ruta2 = new Rectangle(e.CellBounds.Right - 2 * h - 10, e.CellBounds.Top + 4, 2 * h, h);
                    using (var f = new SolidBrush(Color.FromArgb(makro.Steg[e.RowIndex].Farg | unchecked((int)0xFF000000)))) e.Graphics.FillRectangle(f, ruta2);
                    using (var pn = new Pen(Mjuk)) e.Graphics.DrawRectangle(pn, ruta2);
                    e.Handled = true; return;
                }
                if (makro.Steg[e.RowIndex].Bild == null) return;
                e.Paint(e.CellBounds, DataGridViewPaintParts.All);
                var m = makro.Steg[e.RowIndex].Bild; double skala = Math.Min(1, Math.Min((e.CellBounds.Height - 5.0) / m.H, 120.0 / m.W));
                int bw = Math.Max(1, (int)(m.W * skala)), bh = Math.Max(1, (int)(m.H * skala));
                e.Graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
                e.Graphics.DrawImage(m.Visning, new Rectangle(e.CellBounds.Right - bw - 10, e.CellBounds.Top + (e.CellBounds.Height - bh) / 2, bw, bh));
                e.Handled = true;
            };
            lista.CellValuePushed += (s, e) =>
            {
                int v;
                if (e.ColumnIndex == 1 && e.RowIndex < makro.Steg.Count && int.TryParse(Convert.ToString(e.Value), out v) && v >= 0)
                {
                    foreach (var i in ValdaRader().Concat(new[] { e.RowIndex }).Distinct()) makro.Steg[i].Fordrojning = v;
                    andrad = true; lista.Invalidate(); UppdateraStatus();
                }
            };
            lista.DataError += (s, e) => { e.ThrowException = false; };
            lista.CellDoubleClick += (s, e) => { if (e.RowIndex >= 0 && e.ColumnIndex == 2) AndraSteg(e.RowIndex); };
            lista.KeyDown += (s, e) => { if (e.KeyCode == Keys.Delete && !lista.IsCurrentCellInEditMode) { TaBort(); e.Handled = true; } };

            var listram = new Panel { Dock = DockStyle.Fill, Padding = new Padding(18, 6, 18, 6), BackColor = Bg };
            listram.Controls.Add(lista);

            var redigera = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 46, Padding = new Padding(16, 4, 16, 0), BackColor = Bg, WrapContents = false };
            var taBort = new Knappen(Sprak.S("Ta bort", "Delete"), Kort, Ink) { Width = 84 };
            var upp = new Knappen("↑", Kort, Ink) { Width = 40 };
            var ned = new Knappen("↓", Kort, Ink) { Width = 40 };
            var text = new Knappen(Sprak.S("+ Text…", "+ Text…"), Kort, Ink) { Width = 84 };
            var paus = new Knappen(Sprak.S("+ Paus…", "+ Pause…"), Kort, Ink) { Width = 88 };
            var tangent = new Knappen(Sprak.S("+ Tangent…", "+ Key…"), Kort, Ink) { Width = 100 };
            var utanMus = new Knappen(Sprak.S("Ta bort musrörelser", "Remove mouse moves"), Kort, Ink) { Width = 146 };
            var bild = new Knappen(Sprak.S("+ Bild/färg ▾", "+ Image/colour ▾"), Kort, Ink) { Width = 118 };
            bildMeny = NyMeny();
            Action<string, Action> bval = (t, a) => bildMeny.Items.Add(new ToolStripMenuItem(t, null, delegate { a(); }) { ForeColor = Ink });
            bval(Sprak.S("Hitta bild på skärmen…", "Find image on the screen…"), () => LaggTillBild(StegTyp.HittaBild));
            bval(Sprak.S("Om bild finns…", "If image is found…"), () => LaggTillBild(StegTyp.OmBild));
            bval(Sprak.S("Vänta på färg…", "Wait for colour…"), () => LaggTillFarg(StegTyp.VantaFarg));
            bval(Sprak.S("Om färg…", "If colour…"), () => LaggTillFarg(StegTyp.OmFarg));
            bval(Sprak.S("Annars", "Else"), LaggTillAnnars);
            bild.Click += delegate { bildMeny.Show(bild, new Point(0, -2), ToolStripDropDownDirection.AboveRight); };
            var mer = new Knappen(Sprak.S("+ Mer ▾", "+ More ▾"), Kort, Ink) { Width = 84 };
            merMeny = NyMeny();
            Action<string, Action> mval = (t, a) => merMeny.Items.Add(new ToolStripMenuItem(t, null, delegate { a(); }) { ForeColor = Ink });
            mval(Sprak.S("Upprepa markerade steg…", "Repeat selected steps…"), LaggTillUpprepa);
            mval(Sprak.S("Fönster: vänta på, lägg fram, flytta, stäng…", "Window: wait for, bring to front, move, close…"), LaggTillFonster);
            mval(Sprak.S("Öppna program, fil eller webbsida…", "Open a program, file or web page…"), LaggTillOppna);
            mval(Sprak.S("Urklipp: klistra in, skriv, töm, vänta…", "Clipboard: paste, type, clear, wait…"), LaggTillUrklipp);
            mval(Sprak.S("Kör ett annat makro…", "Run another macro…"), LaggTillMakro);
            mer.Click += delegate { merMeny.Show(mer, new Point(0, -2), ToolStripDropDownDirection.AboveRight); };
            taBort.Click += delegate { TaBort(); };
            upp.Click += delegate { Flytta(-1); };
            ned.Click += delegate { Flytta(1); };
            text.Click += delegate { LaggTillText(); };
            paus.Click += delegate { LaggTillPaus(); };
            tangent.Click += delegate { LaggTillTangent(); };
            utanMus.Click += delegate
            {
                int fore = makro.Steg.Count; makro.TaBortMusrorelser();
                if (makro.Steg.Count != fore) { andrad = true; VisaMakro(); status.Text = string.Format(Sprak.S("{0} musrörelser borttagna – väntetiderna är kvar.", "{0} mouse moves removed – the waiting times are kept."), fore - makro.Steg.Count); }
            };
            redigera.Controls.AddRange(new Control[] { taBort, upp, ned, text, paus, tangent, bild, mer, utanMus });

            var fot = new Panel { Dock = DockStyle.Bottom, Height = 64, BackColor = Bg, Padding = new Padding(20, 2, 20, 6) };
            status = new Label { Dock = DockStyle.Top, Height = 22, ForeColor = Ink };
            tangentrad = new Label { Dock = DockStyle.Top, Height = 20, ForeColor = Mjuk,
                Text = Snabbtangenter.BasText + " + R " + Sprak.S("spela in", "record") + "   ·   P " + Sprak.S("spela upp", "play") + Sprak.S(" / fortsätt", " / resume") + "   ·   Ctrl+Q " + Sprak.S("stoppa", "stop") + "   ·   " + Sprak.S("rör musen: paus", "move the mouse: pause") };
            var lank = new LinkLabel { Dock = DockStyle.Top, Height = 20, LinkColor = Bärnsten, ActiveLinkColor = Rod, ForeColor = Mjuk,
                Text = Sprak.Namn + " " + Sprak.Version + Sprak.S(" · gratis och öppen källkod   ·   Vi bygger också system och hemsidor åt företag: pingback.se", " · free and open source   ·   We also build systems and websites for businesses: pingback.se") };
            lank.LinkArea = new LinkArea(lank.Text.Length - 11, 11);
            lank.LinkClicked += delegate { try { System.Diagnostics.Process.Start("https://pingback.se/"); } catch { } };
            fot.Controls.Add(lank); fot.Controls.Add(tangentrad); fot.Controls.Add(status);

            Controls.Add(listram); Controls.Add(redigera); Controls.Add(fot); Controls.Add(val); Controls.Add(verktyg); Controls.Add(huvud);

            KeyDown += (s, e) =>
            {
                if (e.Control && e.KeyCode == Keys.S) { Spara(e.Shift); e.Handled = true; }
                else if (e.Control && e.KeyCode == Keys.O) { Oppna(); e.Handled = true; }
                else if (e.KeyData == (Keys.Control | Keys.Shift | Keys.F5)) { SpelaGanger(); e.Handled = true; }
                else if (e.KeyData == (Keys.Control | Keys.F5)) { SpelaMarkeringen(); e.Handled = true; }
                else if (e.KeyData == (Keys.Shift | Keys.F5)) { SpelaFranMarkoren(); e.Handled = true; }
                else if (e.KeyData == (Keys.Control | Keys.Alt | Keys.F10)) { SpelaSteget(); e.Handled = e.SuppressKeyPress = true; }
            };
            AllowDrop = true;
            DragEnter += (s, e) => { if (e.Data.GetDataPresent(DataFormats.FileDrop)) e.Effect = DragDropEffects.Copy; };
            DragDrop += (s, e) => { var f = (string[])e.Data.GetData(DataFormats.FileDrop); if (f != null && f.Length > 0 && FragaSpara()) OppnaFil(f[0]); };
        }

        internal static void RitaVal(object o, DrawItemEventArgs e)
        {
            var c = (ComboBox)o; bool vald = (e.State & DrawItemState.Selected) != 0 && (e.State & DrawItemState.ComboBoxEdit) == 0;
            using (var b = new SolidBrush(vald ? Color.FromArgb(92, 52, 40) : Kort)) e.Graphics.FillRectangle(b, e.Bounds);
            if (e.Index >= 0) TextRenderer.DrawText(e.Graphics, c.Items[e.Index].ToString(), c.Font, e.Bounds, c.Enabled ? Ink : Mjuk, TextFormatFlags.VerticalCenter | TextFormatFlags.Left);
        }

        static ContextMenuStrip NyMeny() { return new ContextMenuStrip { BackColor = Kort, ForeColor = Ink, ShowImageMargin = false, Renderer = new ToolStripProfessionalRenderer(new MenyFarger()) { RoundedEdges = false }, Font = new Font("Segoe UI", 9.5f) }; }

        void ByggSpelMeny()
        {
            spelMeny = NyMeny();
            string skift = Sprak.S("Skift", "Shift");
            Action<string, string, Action> val = (text, tangent, a) => spelMeny.Items.Add(new ToolStripMenuItem(text, null, delegate { a(); }) { ForeColor = Ink, ShortcutKeyDisplayString = tangent });
            val(Sprak.S("Spela ett visst antal gånger…", "Play a number of times…"), "Ctrl+" + skift + "+F5", SpelaGanger);
            val(Sprak.S("Spela markerade steg", "Play selected steps"), "Ctrl+F5", SpelaMarkeringen);
            val(Sprak.S("Spela från markören till slutet", "Play from the cursor to the end"), skift + "+F5", SpelaFranMarkoren);
            val(Sprak.S("Spela från början till markören", "Play from the start to the cursor"), "", SpelaTillMarkoren);
            val(Sprak.S("Spela steget vid markören och gå till nästa", "Play the step at the cursor and go to the next"), "Ctrl+Alt+F10", SpelaSteget);
            val(Sprak.S("Spela allt och fortsätt sedan spela in", "Play everything, then keep recording"), "", SpelaOchSpelaIn);
            spelMeny.Opening += (s, e) => { bool kan = makro.Steg.Count > 0 && !inspelare.Spelar && !uppspelare.Spelar; foreach (ToolStripItem i in spelMeny.Items) i.Enabled = kan; };
        }

        Label Etikett(string t) { return new Label { Text = t, AutoSize = true, ForeColor = Mjuk, Margin = new Padding(0, 6, 6, 0) }; }

        int[] ValdaRader() { return lista.SelectedRows.Cast<DataGridViewRow>().Select(r => r.Index).Where(i => i < makro.Steg.Count).OrderBy(i => i).ToArray(); }
        int Infogning() { var v = ValdaRader(); return v.Length > 0 ? v.Last() + 1 : makro.Steg.Count; }

        void VisaMakro()
        {
            lista.RowCount = 0; lista.RowCount = makro.Steg.Count;
            upprepa.Value = Math.Min(upprepa.Maximum, Math.Max(0, makro.Upprepa));
            int hi = Array.IndexOf(Hastigheter, makro.Hastighet); hastighet.SelectedIndex = hi >= 0 ? hi : 2;
            folj.Checked = makro.FoljFonster;
            UppdateraStatus(); UppdateraTitel();
        }

        void UppdateraTitel() { Text = (fil != null ? Path.GetFileNameWithoutExtension(fil) + " – " : "") + Sprak.Namn; }

        void UppdateraStatus()
        {
            if (inspelare.Spelar || uppspelare.Spelar) return;
            double s = makro.TotalTid / 1000.0 / makro.Hastighet;
            status.Text = makro.Steg.Count == 0
                ? Sprak.S("Tryck Spela in (eller Ctrl+Skift+Alt+R) och gör det du vill upprepa. Ctrl+Q stoppar.", "Press Record (or Ctrl+Shift+Alt+R) and do what you want to repeat. Ctrl+Q stops.")
                : string.Format(Sprak.S("{0} steg · ca {1:0.0} s per varv · {2}", "{0} steps · about {1:0.0} s per run · {2}"), makro.Steg.Count, s,
                    makro.Upprepa == 0 ? Sprak.S("upprepas tills du stoppar", "repeats until you stop") : makro.Upprepa == 1 ? Sprak.S("spelas en gång", "plays once") : string.Format(Sprak.S("spelas {0} gånger", "plays {0} times"), makro.Upprepa));
        }

        void UppdateraIkon()
        {
            ikon.Text = inspelare.Spelar ? Sprak.S("Spelar in – ", "Recording – ") + inspelare.Antal + Sprak.S(" steg", " steps") : uppspelare.Pausad ? Sprak.S("Pausad", "Paused") : uppspelare.Spelar ? Sprak.S("Spelar upp", "Playing") : Sprak.Namn;
            inspelning.Text = inspelare.Spelar ? "■  " + Sprak.S("Sluta spela in", "Stop recording") : "●  " + Sprak.S("Spela in", "Record");
            spela.Text = "▶  " + (uppspelare.Pausad ? Sprak.S("Fortsätt", "Resume") : Sprak.S("Spela upp", "Play"));
            inspelning.Width = inspelare.Spelar ? 170 : 150;
        }

        void VisaFonster()
        {
            if (!Visible) Show();
            if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
            Activate();
            Win32.LaggForst(Handle);
        }

        // Döljer fönstret helt medan det spelas in eller upp, så att inte heller knappen i aktivitetsfältet syns.
        // Minimera först: då går fokus tillbaka till programmet man var i.
        void Gom()
        {
            if (!Visible) return;
            if (WindowState != FormWindowState.Minimized) WindowState = FormWindowState.Minimized;
            Hide();
        }

        // ---------- inspelning och uppspelning ----------

        void VaxlaInspelning()
        {
            if (uppspelare.Spelar) return;
            if (inspelare.Spelar)
            {
                var steg = inspelare.Stoppa();
                vakt.StoppaSnart();
                UppdateraRuta();
                UppdateraIkon();
                if (steg.Count > 0)
                {
                    int vid = makro.Steg.Count == 0 ? 0 : laggSist ? makro.Steg.Count : Infogning();
                    makro.Steg.InsertRange(vid, steg); andrad = true;
                    VisaMakro();
                    lista.ClearSelection();
                    if (steg.Count > 0) { lista.FirstDisplayedScrollingRowIndex = Math.Max(0, vid); for (int i = vid; i < vid + steg.Count && i < lista.RowCount; i++) lista.Rows[i].Selected = true; }
                }
                laggSist = false;
                Osd.Visa(string.Format(Sprak.S("Inspelningen stoppad – {0} steg", "Recording stopped – {0} steps"), steg.Count), IntPtr.Zero);
                VisaFonster();
                UppdateraStatus();
                return;
            }
            try
            {
                inspelare.MedMusrorelser = musrorelser.Checked;
                inspelare.Starta();
                vakt.Starta(false); // efter inspelaren: då får vakten se Ctrl+Q först och kan svälja det
            }
            catch (Exception e) { if (inspelare.Spelar) inspelare.Stoppa(); MessageBox.Show(this, e.Message, Sprak.Namn, MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
            UppdateraIkon();
            status.Text = Sprak.S("● Spelar in … Ctrl+Q stoppar", "● Recording … Ctrl+Q stops");
            Gom();
            inspelningStart = Environment.TickCount; StartaRuta();
            if (!visaRuta) Osd.Visa(Sprak.S("● Spelar in – Ctrl+Q stoppar", "● Recording – Ctrl+Q stops"), IntPtr.Zero);
        }

        void Spela()
        {
            if (uppspelare.Pausad) { Fortsatt(); return; }
            SpelaDel(makro.Steg, makro.Upprepa, null);
        }

        // Spelar en del av makrot (eller allt) ett visst antal gånger. efterat körs bara om det gick klart utan att stoppas.
        void SpelaDel(System.Collections.Generic.List<Steg> steg, int ganger, Action efterat)
        {
            if (inspelare.Spelar || uppspelare.Spelar) return;
            if (makro.Steg.Count == 0) { Osd.Visa(Sprak.S("Makrot är tomt – spela in något först", "The macro is empty – record something first"), IntPtr.Zero); return; }
            for (int r = 0; r < makro.Steg.Count; r++) makro.Steg[r].Rad = r + 1;
            int felRad; var blockFel = makro.BlockFel(out felRad);
            if (blockFel != null && ReferenceEquals(steg, makro.Steg))
            {
                VisaFonster(); SattMarkor(felRad);
                MessageBox.Show(this, blockFel, Sprak.Namn, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            // Statusrutan får inte skymma det makrot letar efter.
            bool harBild = steg.Any(s => s.ArBild || s.ArFarg || s.Typ == StegTyp.KorMakro); // ett annat makro kan också läsa skärmen
            Win32.UndantaFranBild(ruta.Handle, harBild); Osd.UndantaFranBild(harBild);
            // Utan vakten går det inte att pausa eller stoppa med Ctrl+Q – spela då inte alls.
            try { vakt.Starta(); }
            catch (Exception e) { MessageBox.Show(this, e.Message, Sprak.Namn, MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
            aterstallEfterSpel = Visible && WindowState != FormWindowState.Minimized;
            Gom();
            if (!visaRuta) Osd.Visa(Sprak.S("▶ Spelar upp – rör musen för paus, Ctrl+Q stoppar", "▶ Playing – move the mouse to pause, Ctrl+Q stops"), IntPtr.Zero);
            stegNu = 0; varvNu = 1;
            efterSpel = efterat;
            var del = new Makrot { Upprepa = ganger, Hastighet = makro.Hastighet, FoljFonster = makro.FoljFonster, Mapp = makro.Mapp };
            del.Steg.AddRange(steg);
            uppspelare.Starta(del);
            StartaRuta();
            UppdateraIkon();
        }

        void StartaRuta() { ruta.ValjSkarm(); rutTimer.Start(); UppdateraRuta(); }

        void UppdateraRuta()
        {
            bool aktiv = inspelare.Spelar || uppspelare.Spelar;
            if (!aktiv) rutTimer.Stop();
            if (!aktiv || !visaRuta) { if (ruta.Visible) ruta.Hide(); return; }
            if (inspelare.Spelar)
            {
                int s = (Environment.TickCount - inspelningStart) / 1000;
                ruta.Visa("● " + Sprak.S("Spelar in", "Recording"), s / 60 + ":" + (s % 60).ToString("00") + "  ·  " + inspelare.Antal + Sprak.S(" steg", " steps"), Sprak.S("Ctrl+Q stoppar", "Ctrl+Q stops"), Rod);
                return;
            }
            var var1 = uppspelare.Upprepa == 1 ? "" : Sprak.S("  ·  varv ", "  ·  run ") + varvNu + (uppspelare.Upprepa > 1 ? Sprak.S(" av ", " of ") + uppspelare.Upprepa : "");
            var steg = Sprak.S("Steg ", "Step ") + (stegNu + 1) + Sprak.S(" av ", " of ") + uppspelare.AntalSteg + var1 + (uppspelare.Letar ? Sprak.S("  ·  letar efter bild", "  ·  looking for image") : uppspelare.VantarFonster ? Sprak.S("  ·  väntar på fönster", "  ·  waiting for window") : uppspelare.VantarUrklipp ? Sprak.S("  ·  väntar på urklipp", "  ·  waiting for clipboard") : uppspelare.VantarFarg ? Sprak.S("  ·  väntar på färg", "  ·  waiting for colour") : "");
            var delnamn = uppspelare.Delmakro; if (delnamn != null) steg += Sprak.S("  ·  kör ", "  ·  running ") + (delnamn.Length > 30 ? delnamn.Substring(0, 30) + "…" : delnamn);
            if (uppspelare.Pausad) ruta.Visa("❚❚ " + Sprak.S("Pausad", "Paused"), steg, Sprak.S("Ctrl+Skift+Alt+P fortsätter  ·  Ctrl+Q stoppar", "Ctrl+Shift+Alt+P resumes  ·  Ctrl+Q stops"), Ink);
            else ruta.Visa("▶ " + Sprak.S("Spelar upp", "Playing"), steg, Sprak.S("Rör musen för paus  ·  Ctrl+Q stoppar", "Move the mouse to pause  ·  Ctrl+Q stops"), Bärnsten);
        }

        // För självtestet: det riktiga fönstret, samma väg som knappen och kortkommandot.
        internal bool SpelarIn { get { return inspelare.Spelar; } }
        internal System.Collections.Generic.List<Steg> StegNu { get { return makro.Steg; } }
        internal Ruta RutanNu { get { return ruta; } }
        internal void ProvaVisaRuta(bool v) { visaRuta = v; UppdateraRuta(); } // sparar inte valet
        internal void ProvaSpela() { Spela(); }
        internal void ProvaSpelMeny(int val, int markor, int antalMarkerade)
        {
            VisaMakro(); SattMarkor(markor);
            for (int i = markor; i < markor + antalMarkerade; i++) lista.Rows[i].Selected = true;
            new Action[] { SpelaGanger, SpelaMarkeringen, SpelaFranMarkoren, SpelaTillMarkoren, SpelaSteget, SpelaOchSpelaIn }[val]();
        }
        internal void ProvaInfogaBild(Steg s, bool medAnnars, int markor) { if (markor >= 0) { VisaMakro(); SattMarkor(markor); } InfogaBild(s, medAnnars); }
        internal void ProvaUpprepa(int markor, int antalMarkerade, int ganger)
        {
            VisaMakro(); lista.ClearSelection(); for (int i = markor; i < markor + antalMarkerade; i++) lista.Rows[i].Selected = true;
            InfogaUpprepa(ganger);
        }
        internal void ProvaTaBort(int rad) { SattMarkor(rad); TaBort(); }
        internal int MarkorNu { get { return Markor(); } }
        internal bool SpelarUpp { get { return uppspelare.Spelar; } }
        internal void ProvaVaxlaInspelning() { VaxlaInspelning(); }
        internal void StangUtanFraga() { andrad = false; Close(); }

        // Raden med markören i steglistan.
        int Markor()
        {
            var v = ValdaRader(); int c = lista.CurrentCell != null ? lista.CurrentCell.RowIndex : -1;
            if (c >= 0 && c < makro.Steg.Count && (v.Length == 0 || v.Contains(c))) return c;
            return v.Length > 0 ? v[0] : 0;
        }

        void SattMarkor(int i)
        {
            if (i < 0 || i >= lista.RowCount) return;
            lista.ClearSelection(); lista.CurrentCell = lista.Rows[i].Cells[2]; lista.Rows[i].Selected = true;
        }

        void SpelaGanger()
        {
            if (makro.Steg.Count == 0 || inspelare.Spelar || uppspelare.Spelar) return;
            double n = Dialoger.Tal(this, Sprak.S("Spela ett visst antal gånger", "Play a number of times"), Sprak.S("Hur många gånger? 0 = om och om igen tills du stoppar. Ändrar inte makrots eget antal.", "How many times? 0 = repeat until you stop. Does not change the macro's own number."), Math.Max(2, makro.Upprepa), 0);
            if (n >= 0) SpelaDel(makro.Steg, (int)n, null);
        }

        void SpelaMarkeringen()
        {
            var v = ValdaRader(); if (v.Length == 0) return;
            SpelaDel(v.Select(i => makro.Steg[i]).ToList(), 1, null);
        }

        void SpelaFranMarkoren() { if (makro.Steg.Count > 0) SpelaDel(makro.Steg.Skip(Markor()).ToList(), 1, null); }
        void SpelaTillMarkoren() { if (makro.Steg.Count > 0) SpelaDel(makro.Steg.Take(Markor() + 1).ToList(), 1, null); }

        void SpelaSteget()
        {
            if (makro.Steg.Count == 0 || inspelare.Spelar || uppspelare.Spelar) return;
            int i = Markor(), slut = makro.SlutPaEnhet(i); makro.Steg[i].Rad = i + 1;
            var steg = makro.Steg.Skip(i).Take(slut - i + 1).Select(s => s.Kopia()).ToList();
            steg[0].Fordrojning = steg[0].SlumpMax = 0; // man har redan väntat själv
            SpelaDel(steg, 1, delegate
            {
                int nasta = slut > i ? slut + 1 : makro.Nasta(i, uppspelare.SenasteVillkor); // efter OM: rätt gren
                bool sist = nasta >= makro.Steg.Count;
                SattMarkor(sist ? 0 : nasta);
                if (sist) Osd.Visa(Sprak.S("Det var sista steget – markören är tillbaka överst", "That was the last step – the cursor is back at the top"), IntPtr.Zero);
            });
        }

        void SpelaOchSpelaIn()
        {
            if (makro.Steg.Count == 0 || inspelare.Spelar || uppspelare.Spelar) return;
            laggSist = true;
            SpelaDel(makro.Steg, 1, delegate { VaxlaInspelning(); if (!inspelare.Spelar) { laggSist = false; VisaFonster(); } });
            if (!uppspelare.Spelar) laggSist = false;
        }

        void VisaPaus()
        {
            if (!uppspelare.Pausad) return;
            fonsterVidPaus = Win32.GetForegroundWindow();
            UppdateraIkon();
            status.Text = Sprak.S("❚❚ Pausad – Ctrl+Skift+Alt+P fortsätter, Ctrl+Q stoppar", "❚❚ Paused – Ctrl+Shift+Alt+P resumes, Ctrl+Q stops");
            UppdateraRuta();
            if (!visaRuta) Osd.Visa(status.Text, IntPtr.Zero, 5000);
        }

        void Fortsatt()
        {
            if (Visible && WindowState != FormWindowState.Minimized) aterstallEfterSpel = true;
            Gom();
            // Tillbaka till fönstret där makrot höll på, så att texten inte hamnar i något annat.
            if (fonsterVidPaus != IntPtr.Zero && Win32.IsWindow(fonsterVidPaus) && Win32.GetForegroundWindow() != fonsterVidPaus) Win32.SetForegroundWindow(fonsterVidPaus);
            vakt.Nollstall();
            uppspelare.Fortsatt();
            UppdateraIkon();
            UppdateraRuta();
            if (!visaRuta) Osd.Visa(Sprak.S("▶ Fortsätter – Ctrl+Q stoppar", "▶ Resuming – Ctrl+Q stops"), IntPtr.Zero);
        }

        void Stoppa()
        {
            if (inspelare.Spelar) { VaxlaInspelning(); return; }
            uppspelare.Stoppa();
        }

        void VisaFramsteg(int i, int varv)
        {
            if (!uppspelare.Spelar || uppspelare.Pausad) return;
            status.Text = string.Format(Sprak.S("▶ Steg {0} av {1}", "▶ Step {0} of {1}"), i + 1, uppspelare.AntalSteg) + (uppspelare.Upprepa != 1 ? string.Format(Sprak.S(" · varv {0}", " · run {0}"), varv) + (uppspelare.Upprepa > 1 ? Sprak.S(" av ", " of ") + uppspelare.Upprepa : "") : "");
            ikon.Text = Sprak.S("Spelar upp – steg ", "Playing – step ") + (i + 1);
        }

        void SpelKlart(bool stoppad, string fel)
        {
            var efter = efterSpel; efterSpel = null;
            vakt.StoppaSnart();
            UppdateraRuta();
            UppdateraIkon();
            bool spelarInHarnast = laggSist && !stoppad && fel == null; // fönstret ska då inte blinka till emellan
            if (!spelarInHarnast) laggSist = false;
            if (spelarInHarnast) { }
            else if (aterstallEfterSpel) VisaFonster();
            else if (!Visible) { Show(); WindowState = FormWindowState.Minimized; } // var minimerat före: tillbaka i aktivitetsfältet
            aterstallEfterSpel = false;
            UppdateraStatus();
            if (fel != null) MessageBox.Show(this, fel, Sprak.Namn, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            else if (efter == null || stoppad) Osd.Visa(stoppad ? Sprak.S("■ Uppspelningen stoppad", "■ Playback stopped") : Sprak.S("✓ Klart", "✓ Done"), IntPtr.Zero);
            if (efter != null && !stoppad && fel == null) efter();
        }

        // ---------- redigering ----------

        void TaBort()
        {
            var v = ValdaRader(); if (v.Length == 0) return;
            // Tas början eller slutet av ett block bort följer resten av paret med. Stegen emellan blir kvar om de inte är markerade.
            int fel; foreach (var b in makro.Block(out fel)) if (v.Contains(b[0]) || v.Contains(b.Last())) v = v.Union(b).OrderBy(i => i).ToArray();
            foreach (var i in v.Reverse()) makro.Steg.RemoveAt(i);
            andrad = true; VisaMakro();
            if (makro.Steg.Count > 0) { int n = Math.Min(v[0], makro.Steg.Count - 1); lista.ClearSelection(); lista.Rows[n].Selected = true; lista.CurrentCell = lista.Rows[n].Cells[2]; }
        }

        void Flytta(int riktning)
        {
            var v = ValdaRader(); if (v.Length == 0) return;
            if (riktning < 0 && v[0] == 0) return;
            if (riktning > 0 && v.Last() >= makro.Steg.Count - 1) return;
            var block = v.Select(i => makro.Steg[i]).ToList();
            foreach (var i in v.Reverse()) makro.Steg.RemoveAt(i);
            int ny = v[0] + riktning;
            makro.Steg.InsertRange(ny, block);
            andrad = true; lista.Invalidate(); UppdateraStatus();
            lista.ClearSelection();
            for (int i = ny; i < ny + block.Count; i++) lista.Rows[i].Selected = true;
            lista.CurrentCell = lista.Rows[ny].Cells[2];
            foreach (var i in Enumerable.Range(ny, block.Count)) lista.Rows[i].Selected = true;
        }

        void Infoga(Steg s)
        {
            int vid = Infogning(); makro.Steg.Insert(vid, s); andrad = true; VisaMakro();
            lista.ClearSelection(); lista.Rows[vid].Selected = true; lista.CurrentCell = lista.Rows[vid].Cells[2];
        }

        void LaggTillBild(StegTyp typ)
        {
            var s = new Steg { Typ = typ, Fordrojning = 100, VantaMax = typ == StegTyp.HittaBild ? 10000 : 0, BildMus = typ == StegTyp.HittaBild ? BildMus.Klicka : BildMus.Inget };
            using (var d = new BildDialog(s, true))
                if (d.ShowDialog(this) == DialogResult.OK) InfogaBild(s, d.MedAnnars);
        }

        // Efter ett nytt OM är bara OM-raden markerad: det man spelar in eller lägger till sedan hamnar då inuti.
        void InfogaBild(Steg s, bool medAnnars)
        {
            int vid = Infogning();
            if (s.ArOm)
            {
                makro.Steg.Insert(Math.Min(vid, makro.Steg.Count), new Steg { Typ = StegTyp.SlutOm });
                if (medAnnars) makro.Steg.Insert(vid, new Steg { Typ = StegTyp.Annars });
            }
            makro.Steg.Insert(vid, s); andrad = true; VisaMakro(); SattMarkor(vid);
        }

        void LaggTillFarg(StegTyp typ)
        {
            var s = new Steg { Typ = typ, Fordrojning = 100, VantaMax = typ == StegTyp.VantaFarg ? 10000 : 0 };
            using (var d = new FargDialog(s, true))
                if (d.ShowDialog(this) == DialogResult.OK) InfogaBild(s, d.MedAnnars);
        }

        void LaggTillMakro()
        {
            var s = new Steg { Typ = StegTyp.KorMakro, Antal = 1, Fordrojning = 100 };
            using (var d = new MakroDialog(s, makro.Mapp)) if (d.ShowDialog(this) == DialogResult.OK) Infoga(s);
        }

        void LaggTillAnnars()
        {
            int vid = Infogning(), fel;
            makro.Steg.Insert(vid, new Steg { Typ = StegTyp.Annars }); makro.Block(out fel);
            if (fel == vid || (fel >= 0 && makro.Steg[fel].Typ == StegTyp.Annars))
            {
                makro.Steg.RemoveAt(vid);
                status.Text = Sprak.S("Markera ett steg mellan OM och SLUT OM först. Det får bara finnas ett ANNARS per OM.", "Select a step between IF and END IF first. There can only be one ELSE per IF.");
                return;
            }
            andrad = true; VisaMakro(); SattMarkor(vid);
        }

        void LaggTillUrklipp()
        {
            var s = new Steg { Typ = StegTyp.Urklipp, Klipp = UrklippVal.Klistra, Fordrojning = 100, VantaMax = 5000 };
            using (var d = new UrklippDialog(s)) if (d.ShowDialog(this) == DialogResult.OK) Infoga(s);
        }

        void LaggTillUpprepa()
        {
            double n = Dialoger.Tal(this, Sprak.S("Upprepa markerade steg", "Repeat selected steps"), Sprak.S("Hur många gånger ska stegen köras, varje gång makrot kommer dit?", "How many times should the steps run, each time the macro gets there?"), 2, 0, 1);
            if (n >= 1) InfogaUpprepa((int)n);
        }

        // Läggs runt de markerade stegen. Är inget markerat blir det ett tomt block sist, och nästa steg hamnar inuti.
        void InfogaUpprepa(int ganger)
        {
            var v = ValdaRader(); int fran = v.Length > 0 ? v[0] : makro.Steg.Count, till = v.Length > 0 ? v.Last() + 1 : fran, fel;
            bool delar = makro.Block(out fel).Any(b => { int inne = b.Count(i => i >= fran && i < till); return inne > 0 && inne < b.Length; }); // ett helt block får vara med, inte en bit av det
            if (delar)
            {
                status.Text = Sprak.S("Markera hela blocket (från OM eller UPPREPA till dess SLUT), eller bara steg inuti det.", "Select the whole block (from IF or REPEAT to its END), or only steps inside it.");
                return;
            }
            makro.Steg.Insert(till, new Steg { Typ = StegTyp.SlutUpprepa });
            makro.Steg.Insert(fran, new Steg { Typ = StegTyp.Upprepa, Antal = ganger });
            andrad = true; VisaMakro(); SattMarkor(v.Length > 0 ? till + 1 : fran);
        }

        void LaggTillFonster()
        {
            var s = new Steg { Typ = StegTyp.Fonster, Fordrojning = 100, VantaMax = 10000 };
            using (var d = new FonsterDialog(s)) if (d.ShowDialog(this) == DialogResult.OK) Infoga(s);
        }

        void LaggTillOppna()
        {
            var s = new Steg { Typ = StegTyp.Oppna, Fordrojning = 100 };
            using (var d = new OppnaDialog(s)) if (d.ShowDialog(this) == DialogResult.OK) Infoga(s);
        }

        void LaggTillText()
        {
            string t = Dialoger.Text(this, Sprak.S("Skriv text", "Type text"), Sprak.S("Texten skrivs in där markören står när makrot spelas upp. Enter ger ny rad.", "The text is typed wherever the cursor is during playback. Enter gives a new line."), "");
            if (!string.IsNullOrEmpty(t)) Infoga(new Steg { Typ = StegTyp.Text, Text = t.Replace("\r", ""), Fordrojning = 100 });
        }

        void LaggTillPaus()
        {
            var s = new Steg { Typ = StegTyp.Paus, Fordrojning = 1000 };
            using (var d = new PausDialog(s)) if (d.ShowDialog(this) == DialogResult.OK && Math.Max(s.Fordrojning, s.SlumpMax) > 0) Infoga(s);
        }

        void LaggTillTangent()
        {
            var k = Dialoger.Tangent(this);
            if (k == Keys.None) return;
            var mods = new System.Collections.Generic.List<int>();
            if ((k & Keys.Control) != 0) mods.Add((int)Keys.LControlKey);
            if ((k & Keys.Shift) != 0) mods.Add((int)Keys.LShiftKey);
            if ((k & Keys.Alt) != 0) mods.Add((int)Keys.LMenu);
            int vk = (int)(k & Keys.KeyCode);
            var lista2 = new System.Collections.Generic.List<Steg>();
            foreach (var m in mods) lista2.Add(TangentSteg(m, false, lista2.Count == 0 ? 100 : 20));
            lista2.Add(TangentSteg(vk, false, lista2.Count == 0 ? 100 : 20));
            lista2.Add(TangentSteg(vk, true, 40));
            foreach (var m in Enumerable.Reverse(mods)) lista2.Add(TangentSteg(m, true, 20));
            int vid = Infogning(); makro.Steg.InsertRange(vid, lista2); andrad = true; VisaMakro();
            lista.ClearSelection(); for (int i = vid; i < vid + lista2.Count; i++) lista.Rows[i].Selected = true;
        }

        static Steg TangentSteg(int vk, bool upp, int vanta)
        {
            bool utokad = vk == 0x21 || vk == 0x22 || vk == 0x23 || vk == 0x24 || (vk >= 0x25 && vk <= 0x28) || vk == 0x2D || vk == 0x2E || vk == (int)Keys.RMenu || vk == (int)Keys.RControlKey;
            return new Steg { Typ = StegTyp.Tangent, Vk = vk, Scan = (int)Win32.MapVirtualKey((uint)vk, 0), Utokad = utokad, Upp = upp, Fordrojning = vanta };
        }

        void AndraSteg(int i)
        {
            var s = makro.Steg[i];
            if (s.Typ == StegTyp.Text)
            {
                var t = Dialoger.Text(this, Sprak.S("Ändra text", "Edit text"), Sprak.S("Texten som skrivs in:", "The text to type:"), s.Text);
                if (t != null) { s.Text = t.Replace("\r", ""); andrad = true; lista.InvalidateRow(i); }
            }
            else if (s.ArFarg)
            {
                var k = s.Kopia();
                using (var d = new FargDialog(k, false))
                    if (d.ShowDialog(this) == DialogResult.OK) { makro.Steg[i] = k; andrad = true; lista.InvalidateRow(i); }
            }
            else if (s.Typ == StegTyp.KorMakro)
            {
                using (var d = new MakroDialog(s, makro.Mapp)) if (d.ShowDialog(this) == DialogResult.OK) { andrad = true; lista.InvalidateRow(i); }
            }
            else if (s.ArBild)
            {
                var k = s.Kopia();
                using (var d = new BildDialog(k, false))
                    if (d.ShowDialog(this) == DialogResult.OK) { makro.Steg[i] = k; andrad = true; lista.InvalidateRow(i); }
            }
            else if (s.Typ == StegTyp.Upprepa)
            {
                double n = Dialoger.Tal(this, Sprak.S("Ändra antal", "Edit count"), Sprak.S("Hur många gånger ska stegen köras?", "How many times should the steps run?"), s.Antal, 0, 1);
                if (n >= 1) { s.Antal = (int)n; andrad = true; lista.InvalidateRow(i); UppdateraStatus(); }
            }
            else if (s.Typ == StegTyp.Fonster || s.Typ == StegTyp.Oppna || s.Typ == StegTyp.Urklipp || s.Typ == StegTyp.Paus)
            {
                using (var d = s.Typ == StegTyp.Fonster ? (Form)new FonsterDialog(s) : s.Typ == StegTyp.Oppna ? new OppnaDialog(s) : s.Typ == StegTyp.Urklipp ? (Form)new UrklippDialog(s) : new PausDialog(s))
                    if (d.ShowDialog(this) == DialogResult.OK) { andrad = true; lista.InvalidateRow(i); UppdateraStatus(); }
            }
            else if (s.ArMus)
            {
                var p = Dialoger.Punkt(this, s.X, s.Y);
                if (p.HasValue) { int dx = p.Value.X - s.X, dy = p.Value.Y - s.Y; s.X = p.Value.X; s.Y = p.Value.Y; s.RelX += dx; s.RelY += dy; andrad = true; lista.InvalidateRow(i); }
            }
        }

        // ---------- filer ----------

        string Filter { get { return Sprak.Namn + " (*" + Sprak.Filandelse + ")|*" + Sprak.Filandelse + "|" + Sprak.S("Alla filer", "All files") + " (*.*)|*.*"; } }

        void Oppna()
        {
            if (!FragaSpara()) return;
            using (var d = new OpenFileDialog { Filter = Filter })
                if (d.ShowDialog(this) == DialogResult.OK) OppnaFil(d.FileName);
        }

        public void OppnaFil(string f)
        {
            try { makro = Makrot.Oppna(f); fil = f; andrad = false; VisaMakro(); }
            catch (Exception e) { MessageBox.Show(this, e.Message, Sprak.Namn, MessageBoxButtons.OK, MessageBoxIcon.Warning); }
        }

        bool Spara(bool somNy)
        {
            if (fil == null || somNy)
            {
                using (var d = new SaveFileDialog { Filter = Filter, DefaultExt = Sprak.Filandelse.TrimStart('.'), FileName = fil != null ? Path.GetFileName(fil) : Sprak.S("Mitt makro", "My macro") })
                {
                    if (d.ShowDialog(this) != DialogResult.OK) return false;
                    fil = d.FileName;
                }
            }
            try { makro.Spara(fil); andrad = false; UppdateraTitel(); Osd.Visa(Sprak.S("Sparat", "Saved"), Handle); return true; }
            catch (Exception e) { MessageBox.Show(this, e.Message, Sprak.Namn, MessageBoxButtons.OK, MessageBoxIcon.Warning); return false; }
        }

        bool FragaSpara()
        {
            if (!andrad || makro.Steg.Count == 0) return true;
            var svar = MessageBox.Show(this, Sprak.S("Vill du spara ändringarna i makrot?", "Save the changes to the macro?"), Sprak.Namn, MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);
            if (svar == DialogResult.Cancel) return false;
            if (svar == DialogResult.Yes) return Spara(false);
            return true;
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (inspelare.Spelar) inspelare.Stoppa();
            uppspelare.Stoppa(); vakt.Stoppa();
            if (!FragaSpara()) { e.Cancel = true; return; }
            base.OnFormClosing(e);
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            rutTimer.Dispose(); ruta.Dispose();
            ikon.Visible = false; ikon.Dispose();
            if (tangenter != null) tangenter.Dispose();
            inspelare.Dispose();
            base.OnFormClosed(e);
        }
    }

    // Platt knapp i programmets stil.
    public class MenyFarger : ProfessionalColorTable
    {
        static readonly Color vald = Color.FromArgb(92, 52, 40);
        public override Color MenuItemSelected { get { return vald; } }
        public override Color MenuItemBorder { get { return vald; } }
        public override Color ToolStripDropDownBackground { get { return Huvudfonster.Kort; } }
        public override Color MenuBorder { get { return Huvudfonster.Linje; } }
    }

    public class Knappen : Button
    {
        public Knappen(string text, Color bak, Color fram)
        {
            Text = text; BackColor = bak; ForeColor = fram; FlatStyle = FlatStyle.Flat; Height = 36; Cursor = Cursors.Hand;
            FlatAppearance.BorderColor = Color.FromArgb(58, 50, 44); FlatAppearance.BorderSize = bak == Huvudfonster.Kort ? 1 : 0;
            Font = new Font("Segoe UI Semibold", 9.5f); Margin = new Padding(0, 0, 8, 0); UseVisualStyleBackColor = false;
        }

        // Windows ritar avstängda knappar i svart, vilket inte går att läsa mot den mörka bakgrunden.
        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e); if (Enabled) return;
            using (var b = new SolidBrush(Huvudfonster.Kort)) e.Graphics.FillRectangle(b, 1, 1, Width - 2, Height - 2);
            TextRenderer.DrawText(e.Graphics, Text, Font, ClientRectangle, Color.FromArgb(120, 108, 98), TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        }
    }
}
