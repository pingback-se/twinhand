using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace Twinhand
{
    // Gemensam stil och byggklossar för dialogerna där man ställer in ett steg.
    public class StegDialog : Form
    {
        protected Knappen ok;

        protected StegDialog(string titel, int hojd)
        {
            Text = titel;
            FormBorderStyle = FormBorderStyle.FixedDialog; MaximizeBox = MinimizeBox = ShowInTaskbar = false; StartPosition = FormStartPosition.CenterParent;
            BackColor = Huvudfonster.Bg; ForeColor = Huvudfonster.Ink; Font = new Font("Segoe UI", 9.5f);
            AutoScaleMode = AutoScaleMode.Dpi; AutoScaleDimensions = new SizeF(96, 96); ClientSize = new Size(520, hojd);
        }

        protected void OkAvbryt(int y)
        {
            ok = new Knappen("OK", Huvudfonster.Bärnsten, Color.FromArgb(30, 20, 10)) { Width = 96, Location = new Point(304, y), DialogResult = DialogResult.OK };
            var avbryt = new Knappen(Sprak.S("Avbryt", "Cancel"), Huvudfonster.Kort, Huvudfonster.Ink) { Width = 96, Location = new Point(406, y), DialogResult = DialogResult.Cancel };
            Controls.Add(ok); Controls.Add(avbryt); AcceptButton = ok; CancelButton = avbryt;
        }

        // Gör Twinhands fönster osynliga medan skärmen läses, så att det som ligger bakom syns.
        protected void UtanFonster(Action a, Label felrad)
        {
            var fonster = Application.OpenForms.Cast<Form>().Where(f => f.Visible && (f == this || f == Owner)).ToArray();
            foreach (var f in fonster) f.Opacity = 0;
            try { Vanta(250); a(); }
            catch (Exception e) { felrad.Text = e.Message; }
            finally { foreach (var f in fonster) f.Opacity = 1; Win32.LaggForst(Handle); }
        }
        protected static void Vanta(int ms) { var slut = DateTime.UtcNow.AddMilliseconds(ms); while (DateTime.UtcNow < slut) { Application.DoEvents(); System.Threading.Thread.Sleep(10); } }

        protected Label Text2(string t, int x, int y, int w, int h = 20) { var l = new Label { Text = t, Location = new Point(x, y), Size = new Size(w, h), ForeColor = Huvudfonster.Mjuk }; Controls.Add(l); return l; }
        protected Knappen Knapp2(string t, int x, int y, int w, EventHandler e) { var k = new Knappen(t, Huvudfonster.Kort, Huvudfonster.Ink) { Location = new Point(x, y), Width = w }; k.Click += e; Controls.Add(k); return k; }
        protected CheckBox Kryss(string t, int x, int y, bool p) { var c = new CheckBox { Text = t, Location = new Point(x, y), AutoSize = true, Checked = p }; Controls.Add(c); return c; }
        protected RadioButton Radio(string t, int x, int y, bool p) { var c = new RadioButton { Text = t, Location = new Point(x, y), AutoSize = true, Checked = p }; Controls.Add(c); return c; }
        protected TextBox Falt(int x, int y, int w, string t) { var c = new TextBox { Text = t, Location = new Point(x, y), Width = w, BackColor = Huvudfonster.Kort, ForeColor = Huvudfonster.Ink, BorderStyle = BorderStyle.FixedSingle }; Controls.Add(c); return c; }
        protected NumericUpDown Tal(int x, int y, int max, int dec, decimal v, int min = 0)
        {
            var n = new NumericUpDown { Location = new Point(x, y), Width = 78, Minimum = min, Maximum = max, DecimalPlaces = dec, Value = Math.Max(min, Math.Min(max, v)), BackColor = Huvudfonster.Kort, ForeColor = Huvudfonster.Ink, BorderStyle = BorderStyle.FixedSingle };
            Controls.Add(n); return n;
        }
        protected ComboBox Val(int x, int y, int vald, params string[] t)
        {
            var c = new ComboBox { Location = new Point(x, y), Width = 200, DropDownStyle = ComboBoxStyle.DropDownList, FlatStyle = FlatStyle.Flat, BackColor = Huvudfonster.Kort, ForeColor = Huvudfonster.Ink, DrawMode = DrawMode.OwnerDrawFixed };
            c.DrawItem += Huvudfonster.RitaVal; c.Items.AddRange(t); c.SelectedIndex = vald; Controls.Add(c); return c;
        }
    }

    // Vänta på, lägg fram, flytta, minimera, maximera eller stäng ett fönster.
    public class FonsterDialog : StegDialog
    {
        readonly Steg s; readonly ComboBox gor, oppna, miss; readonly TextBox titel, program; readonly NumericUpDown vanta, x, y, bredd, hojd; readonly Label svar; readonly Knappen prova;
        readonly List<IntPtr> fonster = new List<IntPtr>();

        public FonsterDialog(Steg steg) : base(Sprak.S("Fönster", "Window"), 424)
        {
            s = steg;
            Text2(Sprak.S("Gör så här", "Do this"), 18, 21, 170);
            gor = Val(192, 18, (int)s.Gor, Sprak.S("Vänta tills fönstret finns", "Wait until the window exists"), Sprak.S("Vänta tills fönstret är borta", "Wait until the window is gone"), Sprak.S("Lägg fönstret längst fram", "Bring the window to the front"), Sprak.S("Flytta eller ändra storlek", "Move or resize"), Sprak.S("Minimera", "Minimise"), Sprak.S("Maximera", "Maximise"), Sprak.S("Stäng", "Close"));
            gor.Width = 310;

            Text2(Sprak.S("Hämta från", "Take from"), 18, 61, 170);
            oppna = Val(192, 58, 0, Sprak.S("Välj ett öppet fönster…", "Pick an open window…")); oppna.Width = 310;
            uint jag = (uint)System.Diagnostics.Process.GetCurrentProcess().Id;
            foreach (var h in Fonster.Synliga()) if (Win32.ProcessId(h) != jag) { fonster.Add(h); oppna.Items.Add(Win32.Titel(h) + "  –  " + Win32.ProcessNamn(h)); }
            oppna.SelectedIndexChanged += delegate { if (oppna.SelectedIndex > 0) Hamta(fonster[oppna.SelectedIndex - 1]); };

            Text2(Sprak.S("Titeln innehåller", "Title contains"), 18, 97, 170); titel = Falt(192, 94, 310, s.FTitel);
            Text2(Sprak.S("Program", "Program"), 18, 129, 170); program = Falt(192, 126, 310, s.FProcess);
            Text2(Sprak.S("Det räcker att fylla i det ena. Ta gärna bort den del av titeln som ändras, till exempel ett filnamn. Passar flera fönster tas det översta.", "One of them is enough. Remove any part of the title that changes, such as a file name. If several windows match, the topmost is used."), 192, 154, 316, 54);

            Text2(Sprak.S("Vänta högst", "Wait at most"), 18, 217, 170); vanta = Tal(192, 214, 86400, 1, (decimal)(s.VantaMax / 1000.0)); Text2(Sprak.S("sekunder", "seconds"), 278, 217, 200);
            Text2(Sprak.S("Om det inte går", "If it does not work"), 18, 251, 170); miss = Val(192, 248, s.StoppaOmMiss ? 0 : 1, Sprak.S("Stoppa makrot", "Stop the macro"), Sprak.S("Fortsätt ändå", "Go on anyway"));

            Text2(Sprak.S("Ny plats (X, Y)", "New position (X, Y)"), 18, 291, 170); x = Tal(192, 288, 100000, 0, s.X, -100000); y = Tal(278, 288, 100000, 0, s.Y, -100000);
            Text2(Sprak.S("Bredd och höjd", "Width and height"), 18, 323, 170); bredd = Tal(192, 320, 100000, 0, s.Bredd); hojd = Tal(278, 320, 100000, 0, s.Hojd); Text2(Sprak.S("0 = behåll storleken", "0 = keep the size"), 364, 323, 150);

            prova = Knapp2(Sprak.S("Finns det nu?", "Is it there now?"), 18, 374, 124, delegate { Prova(); });
            svar = Text2("", 150, 376, 148, 36); svar.ForeColor = Huvudfonster.Bärnsten;
            OkAvbryt(374);
            gor.SelectedIndexChanged += delegate { Visa(); }; titel.TextChanged += delegate { Visa(); }; program.TextChanged += delegate { Visa(); };
            FormClosing += (o, e) => { if (DialogResult == DialogResult.OK) Las(); };
            Visa();
        }

        void Visa()
        {
            x.Enabled = y.Enabled = bredd.Enabled = hojd.Enabled = gor.SelectedIndex == (int)FonsterVal.Flytta;
            ok.Enabled = prova.Enabled = titel.Text.Trim().Length > 0 || Fonster.Program(program.Text).Length > 0;
        }

        void Hamta(IntPtr h)
        {
            titel.Text = Win32.Titel(h); program.Text = Win32.ProcessNamn(h); Win32.RECT r;
            if (!Win32.IsIconic(h) && Win32.GetWindowRect(h, out r)) { x.Value = r.Left; y.Value = r.Top; bredd.Value = r.W; hojd.Value = r.H; }
        }

        void Prova() { var h = Fonster.Hitta(titel.Text, program.Text); svar.Text = h == IntPtr.Zero ? Sprak.S("Nej, hittades inte", "No, not found") : Sprak.S("Ja: ", "Yes: ") + Win32.Titel(h); }

        internal void ProvaFyll(string t, string p) { titel.Text = t; program.Text = p; }
        internal bool KanOk { get { return ok.Enabled; } }

        void Las()
        {
            s.Gor = (FonsterVal)gor.SelectedIndex; s.FTitel = titel.Text.Trim(); s.FProcess = Fonster.Program(program.Text); s.VantaMax = (int)(vanta.Value * 1000); s.StoppaOmMiss = miss.SelectedIndex == 0;
            s.X = (int)x.Value; s.Y = (int)y.Value; s.Bredd = (int)bredd.Value; s.Hojd = (int)hojd.Value;
        }
    }

    // Vanlig paus eller en som slumpas mellan två tider.
    public class PausDialog : StegDialog
    {
        public PausDialog(Steg s) : base(Sprak.S("Paus", "Pause"), 176)
        {
            Text2(Sprak.S("Vänta", "Wait"), 18, 21, 170); var fran = Tal(192, 18, 86400, 2, (decimal)(s.Fordrojning / 1000.0)); Text2(Sprak.S("sekunder", "seconds"), 278, 21, 200);
            var slumpa = Kryss(Sprak.S("Slumpa, upp till", "Random, up to"), 18, 55, s.Slumpad);
            var till = Tal(192, 54, 86400, 2, (decimal)(Math.Max(s.Fordrojning, s.SlumpMax) / 1000.0)); Text2(Sprak.S("sekunder", "seconds"), 278, 57, 200);
            Text2(Sprak.S("Med slumpad paus blir väntan olika lång varje gång.", "A random pause has a different length each time."), 18, 90, 484);
            OkAvbryt(124);
            fran.Increment = till.Increment = 0.5m; till.Enabled = slumpa.Checked;
            slumpa.CheckedChanged += delegate { till.Enabled = slumpa.Checked; if (slumpa.Checked && till.Value <= fran.Value) till.Value = Math.Min(till.Maximum, fran.Value * 2 + (fran.Value == 0 ? 1 : 0)); };
            Shown += delegate { fran.Select(0, fran.Text.Length); fran.Focus(); };
            FormClosing += (o, e) =>
            {
                if (DialogResult != DialogResult.OK) return;
                int a = (int)Math.Round(fran.Value * 1000), b = slumpa.Checked ? (int)Math.Round(till.Value * 1000) : 0;
                s.Fordrojning = slumpa.Checked ? Math.Min(a, b) : a; s.SlumpMax = slumpa.Checked ? Math.Max(a, b) : 0; // går att skriva tiderna i vilken ordning som helst
            };
        }
    }

    // Lägg in, klistra in, skriv, töm eller vänta på text i urklipp.
    public class UrklippDialog : StegDialog
    {
        public UrklippDialog(Steg s) : base(Sprak.S("Urklipp", "Clipboard"), 330)
        {
            Text2(Sprak.S("Gör så här", "Do this"), 18, 21, 120);
            var gor = Val(142, 18, (int)s.Klipp, Sprak.S("Lägg en text i urklipp", "Copy a text to the clipboard"), Sprak.S("Klistra in en text (Ctrl+V)", "Paste a text (Ctrl+V)"), Sprak.S("Skriv det som ligger i urklipp", "Type what is on the clipboard"), Sprak.S("Töm urklipp", "Clear the clipboard"), Sprak.S("Vänta tills det finns text", "Wait until there is text"));
            gor.Width = 360;
            var hjalp = Text2("", 142, 50, 360, 54);
            var etikett = Text2(Sprak.S("Text", "Text"), 18, 113, 120);
            var text = Falt(142, 110, 360, s.Text.Replace("\n", "\r\n")); text.Multiline = true; text.AcceptsReturn = true; text.ScrollBars = ScrollBars.Vertical; text.Height = 150;
            var ev = Text2(Sprak.S("Vänta högst", "Wait at most"), 18, 113, 120); var vanta = Tal(142, 110, 86400, 1, (decimal)(s.VantaMax / 1000.0)); var es = Text2(Sprak.S("sekunder", "seconds"), 228, 113, 200);
            var em = Text2(Sprak.S("Om det inte går", "If it does not work"), 18, 147, 120); var miss = Val(142, 144, s.StoppaOmMiss ? 0 : 1, Sprak.S("Stoppa makrot", "Stop the macro"), Sprak.S("Fortsätt ändå", "Go on anyway"));
            OkAvbryt(280);
            Action visa = () =>
            {
                var v = (UrklippVal)gor.SelectedIndex; bool t = v == UrklippVal.Satt || v == UrklippVal.Klistra, w = v == UrklippVal.Vanta;
                etikett.Visible = text.Visible = t; ev.Visible = vanta.Visible = es.Visible = em.Visible = miss.Visible = w;
                hjalp.Text = new[] {
                    Sprak.S("Byter ut det som ligger i urklipp. Sedan kan makrot klistra in det var som helst.", "Replaces what is on the clipboard. The macro can then paste it anywhere."),
                    Sprak.S("Går fortare än att skriva långa texter tecken för tecken. Byter ut det som låg i urklipp.", "Faster than typing long texts one character at a time. Replaces what was on the clipboard."),
                    Sprak.S("Skriver texten med tangenttryck. Bra där det inte går att klistra in.", "Types the text with key presses. Useful where pasting is not possible."),
                    Sprak.S("Gör det här före Ctrl+C, så vet makrot säkert när något nytt har kopierats.", "Do this before Ctrl+C, so the macro knows for sure when something new has been copied."),
                    Sprak.S("Säkrast så här: Töm urklipp, sedan Ctrl+C, sedan det här steget.", "Safest order: Clear the clipboard, then Ctrl+C, then this step.") }[gor.SelectedIndex];
                ok.Enabled = !t || text.TextLength > 0;
            };
            gor.SelectedIndexChanged += delegate { visa(); }; text.TextChanged += delegate { visa(); }; visa();
            FormClosing += (o, e) =>
            {
                if (DialogResult != DialogResult.OK) return;
                s.Klipp = (UrklippVal)gor.SelectedIndex; s.Text = text.Visible ? text.Text.Replace("\r", "") : ""; s.VantaMax = (int)(vanta.Value * 1000); s.StoppaOmMiss = miss.SelectedIndex == 0;
            };
        }
    }

    // Öppna program, fil, mapp eller webbsida.
    public class OppnaDialog : StegDialog
    {
        public OppnaDialog(Steg s) : base(Sprak.S("Öppna program, fil eller webbsida", "Open a program, file or web page"), 262)
        {
            Text2(Sprak.S("Vad ska öppnas?", "What should be opened?"), 18, 14, 484);
            var vad = Falt(18, 38, 372, s.Text);
            Knapp2(Sprak.S("Bläddra…", "Browse…"), 402, 32, 100, delegate
            {
                using (var d = new OpenFileDialog { DereferenceLinks = false, Filter = Sprak.S("Alla filer", "All files") + " (*.*)|*.*" }) if (d.ShowDialog(this) == DialogResult.OK) vad.Text = d.FileName;
            });
            Text2(Sprak.S("Till exempel notepad, C:\\Mapp\\fil.xlsx eller https://pingback.se", "For example notepad, C:\\Folder\\file.xlsx or https://pingback.se"), 18, 68, 484);
            Text2(Sprak.S("Tillägg till programmet (behövs sällan)", "Arguments for the program (rarely needed)"), 18, 100, 484);
            var argument = Falt(18, 124, 484, s.Argument);
            Text2(Sprak.S("Makrot går vidare direkt. Lägg till Fönster → Vänta efteråt, så hinner programmet starta.", "The macro goes on at once. Add Window → Wait after this step so the program has time to start."), 18, 156, 484, 40);
            var svar = Text2("", 126, 210, 172, 40); svar.ForeColor = Huvudfonster.Bärnsten;
            var prova = Knapp2(Sprak.S("Prova nu", "Test now"), 18, 210, 100, delegate
            {
                try { svar.Text = ""; Uppspelare.Oppna(vad.Text, argument.Text); } catch (Exception e) { svar.Text = e.Message; }
            });
            OkAvbryt(210);
            Action visa = () => ok.Enabled = prova.Enabled = vad.Text.Trim().Trim('"').Length > 0;
            vad.TextChanged += delegate { visa(); }; visa();
            FormClosing += (o, e) => { if (DialogResult == DialogResult.OK) { s.Text = vad.Text.Trim(); s.Argument = argument.Text.Trim(); } };
        }
    }
}
