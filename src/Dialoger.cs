using System;
using System.Drawing;
using System.Globalization;
using System.Windows.Forms;

namespace Twinhand
{
    // Små dialogrutor i programmets stil.
    public static class Dialoger
    {
        static Form Ram(IWin32Window agare, string titel, string fraga, int hojd, out Panel innehall, out Button ok)
        {
            var f = new Form
            {
                Text = titel, FormBorderStyle = FormBorderStyle.FixedDialog, MaximizeBox = false, MinimizeBox = false, ShowInTaskbar = false,
                StartPosition = FormStartPosition.CenterParent, BackColor = Huvudfonster.Bg, ForeColor = Huvudfonster.Ink, Font = new Font("Segoe UI", 9.5f),
                AutoScaleMode = AutoScaleMode.Dpi, AutoScaleDimensions = new SizeF(96, 96), ClientSize = new Size(460, hojd)
            };
            var etikett = new Label { Text = fraga, Location = new Point(18, 14), Size = new Size(424, 40), ForeColor = Huvudfonster.Mjuk };
            innehall = new Panel { Location = new Point(18, 56), Size = new Size(424, hojd - 110) };
            ok = new Knappen("OK", Huvudfonster.Bärnsten, Color.FromArgb(30, 20, 10)) { Width = 96, Location = new Point(240, hojd - 46), DialogResult = DialogResult.OK };
            var avbryt = new Knappen(Sprak.S("Avbryt", "Cancel"), Huvudfonster.Kort, Huvudfonster.Ink) { Width = 96, Location = new Point(346, hojd - 46), DialogResult = DialogResult.Cancel };
            f.Controls.AddRange(new Control[] { etikett, innehall, ok, avbryt });
            f.AcceptButton = ok; f.CancelButton = avbryt;
            return f;
        }

        // Returnerar null om användaren avbryter.
        public static string Text(IWin32Window agare, string titel, string fraga, string start)
        {
            Panel p; Button ok;
            using (var f = Ram(agare, titel, fraga, 260, out p, out ok))
            {
                var t = new TextBox { Multiline = true, AcceptsReturn = true, ScrollBars = ScrollBars.Vertical, Dock = DockStyle.Fill, Text = (start ?? "").Replace("\n", "\r\n"),
                    BackColor = Huvudfonster.Kort, ForeColor = Huvudfonster.Ink, BorderStyle = BorderStyle.FixedSingle, Font = new Font("Segoe UI", 10.5f) };
                p.Controls.Add(t);
                f.AcceptButton = null; // Enter = ny rad
                return f.ShowDialog(agare) == DialogResult.OK ? t.Text : null;
            }
        }

        // Returnerar -1 om användaren avbryter.
        public static double Tal(IWin32Window agare, string titel, string fraga, double start, int decimaler = 2, int min = 0)
        {
            Panel p; Button ok;
            using (var f = Ram(agare, titel, fraga, 160, out p, out ok))
            {
                var n = new NumericUpDown { Minimum = min, Maximum = 86400, DecimalPlaces = decimaler, Increment = decimaler == 0 ? 1 : 0.5m, Value = (decimal)Math.Max(min, Math.Min(86400, start)), Width = 120,
                    BackColor = Huvudfonster.Kort, ForeColor = Huvudfonster.Ink };
                p.Controls.Add(n);
                f.Shown += delegate { n.Select(0, n.Text.Length); n.Focus(); };
                return f.ShowDialog(agare) == DialogResult.OK ? (double)n.Value : -1;
            }
        }

        // Fångar en tangentkombination. Returnerar Keys.None om användaren avbryter.
        public static Keys Tangent(IWin32Window agare)
        {
            Panel p; Button ok; Keys vald = Keys.None;
            using (var f = Ram(agare, Sprak.S("Lägg till tangent", "Add key"), Sprak.S("Tryck tangenten eller kombinationen (t.ex. Ctrl+C, F5, Enter). Klicka sedan OK.", "Press the key or combination (e.g. Ctrl+C, F5, Enter). Then click OK."), 170, out p, out ok))
            {
                var visa = new Label { Dock = DockStyle.Fill, Font = new Font("Segoe UI Semibold", 15f), ForeColor = Huvudfonster.Bärnsten, Text = "…", TextAlign = ContentAlignment.MiddleLeft };
                p.Controls.Add(visa);
                f.KeyPreview = true; f.AcceptButton = null; f.CancelButton = null;
                f.PreviewKeyDown += (s, e) => { e.IsInputKey = true; };
                foreach (Control c in f.Controls) c.PreviewKeyDown += (s, e) => { e.IsInputKey = true; };
                f.KeyDown += (s, e) =>
                {
                    var kod = e.KeyCode;
                    if (kod == Keys.ControlKey || kod == Keys.ShiftKey || kod == Keys.Menu) return;
                    vald = e.KeyData; e.Handled = true; e.SuppressKeyPress = true;
                    visa.Text = (e.Control ? "Ctrl+" : "") + (e.Shift ? Sprak.S("Skift+", "Shift+") : "") + (e.Alt ? "Alt+" : "") + Steg.TangentNamn((int)kod);
                };
                return f.ShowDialog(agare) == DialogResult.OK ? vald : Keys.None;
            }
        }

        public static Point? Punkt(IWin32Window agare, int x, int y)
        {
            Panel p; Button ok;
            using (var f = Ram(agare, Sprak.S("Ändra plats", "Edit position"), Sprak.S("Var på skärmen ska musen vara? (bildpunkter från skärmens övre vänstra hörn)", "Where on the screen should the mouse be? (pixels from the top-left corner of the screen)"), 160, out p, out ok))
            {
                var nx = new NumericUpDown { Minimum = -100000, Maximum = 100000, Value = x, Width = 100, Location = new Point(24, 0), BackColor = Huvudfonster.Kort, ForeColor = Huvudfonster.Ink };
                var ny = new NumericUpDown { Minimum = -100000, Maximum = 100000, Value = y, Width = 100, Location = new Point(160, 0), BackColor = Huvudfonster.Kort, ForeColor = Huvudfonster.Ink };
                p.Controls.AddRange(new Control[] { new Label { Text = "X", Location = new Point(0, 3), AutoSize = true }, nx, new Label { Text = "Y", Location = new Point(136, 3), AutoSize = true }, ny });
                if (f.ShowDialog(agare) != DialogResult.OK) return null;
                return new Point((int)nx.Value, (int)ny.Value);
            }
        }
    }
}
