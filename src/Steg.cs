using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;

namespace Twinhand
{
    public enum StegTyp { Tangent, Musknapp, Flytta, Hjul, Text, Paus, HittaBild, OmBild, Annars, SlutOm, Upprepa, SlutUpprepa, Fonster, Oppna, Urklipp, VantaFarg, OmFarg, KorMakro }
    public enum UrklippVal { Satt, Klistra, Skriv, Tom, Vanta }
    public enum FonsterVal { Vanta, VantaBorta, Fram, Flytta, Minimera, Maximera, Stang }
    public enum BildMus { Inget, Flytta, Klicka, Dubbelklicka, Hogerklicka }
    public enum Knapp { Vanster, Hoger, Mitten, X1, X2 }

    // Ett steg i makrot. Fordrojning = väntetid i ms innan steget utförs.
    public class Steg
    {
        public StegTyp Typ;
        public int Fordrojning;
        // tangent
        public int Vk, Scan; public bool Utokad;
        // tangent och musknapp
        public bool Upp;
        // mus
        public Knapp Knapp; public int X, Y; public int Hjul; public bool Horisontell;
        // fönstret som låg under musen (för klick som följer fönstret)
        public string FProcess = "", FKlass = "", FTitel = ""; public int RelX, RelY; public bool HarFonster;
        // text
        public string Text = "";
        // bild på skärmen
        public BildMall Bild; public int Tolerans = 10, VantaMax; public bool Inte, StoppaOmMiss = true; public BildMus BildMus; public System.Drawing.Rectangle Omrade; // tomt = hela skärmen
        // upprepa en del, fönster (FTitel och FProcess säger vilket, X och Y vart det flyttas) och öppna (Text = vad)
        public int Antal = 2; public FonsterVal Gor; public int Bredd, Hojd; public string Argument = "";
        // urklipp (Text = det som läggs in) och slumpad paus (SlumpMax = längsta tiden i ms, Fordrojning = kortaste)
        public UrklippVal Klipp; public int SlumpMax;
        public bool Slumpad { get { return SlumpMax > Fordrojning; } }
        public double Vantetid(Random slump) { return Slumpad ? Fordrojning + slump.NextDouble() * (SlumpMax - Fordrojning) : Fordrojning; }
        public int Farg;        // 0xRRGGBB, för färgstegen. X och Y är punkten och kan följa ett fönster precis som ett klick.
        public int Rad; // radnummer i listan, för felmeddelanden

        public bool ArBild { get { return Typ == StegTyp.HittaBild || Typ == StegTyp.OmBild; } }
        public bool ArFarg { get { return Typ == StegTyp.VantaFarg || Typ == StegTyp.OmFarg; } }
        public bool ArOm { get { return Typ == StegTyp.OmBild || Typ == StegTyp.OmFarg; } }
        public bool ArBlock { get { return ArOm || Typ == StegTyp.Annars || Typ == StegTyp.SlutOm || Typ == StegTyp.Upprepa || Typ == StegTyp.SlutUpprepa; } }

        public bool ArMus { get { return Typ == StegTyp.Musknapp || Typ == StegTyp.Flytta || Typ == StegTyp.Hjul; } }

        public Steg Kopia() { return (Steg)MemberwiseClone(); }

        public string Beskrivning()
        {
            switch (Typ)
            {
                case StegTyp.Tangent: return TangentNamn(Vk) + (Upp ? Sprak.S("  släpp", "  up") : Sprak.S("  tryck", "  down"));
                case StegTyp.Musknapp: return KnappNamn(Knapp) + (Upp ? Sprak.S(" släpp", " up") : Sprak.S(" tryck", " down")) + "  " + Plats();
                case StegTyp.Flytta: return Sprak.S("Flytta musen  ", "Move mouse  ") + Plats();
                case StegTyp.Hjul: return (Horisontell ? Sprak.S("Rulla i sidled ", "Scroll sideways ") : Sprak.S("Rulla ", "Scroll ")) + (Hjul > 0 ? "▲ " : "▼ ") + Math.Abs(Hjul / 120.0).ToString("0.#") + "  " + Plats();
                case StegTyp.Text: return Sprak.S("Skriv text  ", "Type text  ") + "\"" + (Text.Length > 60 ? Text.Substring(0, 60) + "…" : Text).Replace("\n", "⏎") + "\"";
                case StegTyp.HittaBild: return Sprak.S("Hitta bild", "Find image") + BildVal();
                case StegTyp.OmBild: return Inte ? Sprak.S("OM bilden INTE finns", "IF image is NOT found") + BildVal() : Sprak.S("OM bilden finns", "IF image is found") + BildVal();
                case StegTyp.Annars: return Sprak.S("ANNARS", "ELSE");
                case StegTyp.SlutOm: return Sprak.S("SLUT OM", "END IF");
                case StegTyp.Upprepa: return Sprak.S("UPPREPA ", "REPEAT ") + Antal + Sprak.S(" gånger", " times");
                case StegTyp.SlutUpprepa: return Sprak.S("SLUT UPPREPA", "END REPEAT");
                case StegTyp.Fonster: return FonsterText();
                case StegTyp.Oppna: return Sprak.S("Öppna  ", "Open  ") + Kort(Text, 70) + (Argument.Length > 0 ? "  " + Kort(Argument, 50) : "");
                case StegTyp.Urklipp: return UrklippText();
                case StegTyp.VantaFarg:
                case StegTyp.OmFarg: return FargText();
                case StegTyp.KorMakro: return Sprak.S("Kör makrot  ", "Run macro  ") + Kort(MakroNamn(), 60) + (Antal > 1 ? "  ·  " + Antal + Sprak.S(" gånger", " times") : "");
                default: return Slumpad ? string.Format(Sprak.S("Paus  ·  slumpas mellan {0:0.##} och {1:0.##} s", "Pause  ·  random between {0:0.##} and {1:0.##} s"), Fordrojning / 1000.0, SlumpMax / 1000.0) : Sprak.S("Paus", "Pause");
            }
        }

        public static string FargNamn(int f) { return "#" + (f & 0xFFFFFF).ToString("X6"); }
        public static bool LasFarg(string t, out int f) { t = (t ?? "").Trim().TrimStart('#'); f = 0; return t.Length == 6 && int.TryParse(t, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out f); }

        // Gör att platsen räknas från fönstrets hörn. Inget fönster = fast plats på skärmen.
        public void KopplaFonster(IntPtr h)
        {
            Win32.RECT r; HarFonster = Win32.GetWindowRect(h, out r);
            if (!HarFonster) { FProcess = FKlass = FTitel = ""; RelX = RelY = 0; return; }
            FProcess = Win32.ProcessNamn(h); FKlass = Win32.Klass(h); FTitel = Win32.Titel(h); RelX = X - r.Left; RelY = Y - r.Top;
        }

        string FargText()
        {
            string f = FargNamn(Farg), t = Typ == StegTyp.OmFarg ? (Inte ? Sprak.S("OM färgen INTE är ", "IF colour is NOT ") : Sprak.S("OM färgen är ", "IF colour is ")) : (Inte ? Sprak.S("Vänta tills färgen inte är ", "Wait until colour is not ") : Sprak.S("Vänta på färgen ", "Wait for colour "));
            return t + f + Sprak.S("  vid ", "  at ") + Plats() + (VantaMax > 0 ? Sprak.S("  ·  väntar högst ", "  ·  waits up to ") + (VantaMax / 1000.0).ToString("0.#") + " s" : "");
        }

        string MakroNamn() { try { return System.IO.Path.GetFileNameWithoutExtension(Text); } catch (ArgumentException) { return Text; } }

        static string Kort(string t, int max) { return t.Length > max ? t.Substring(0, max) + "…" : t; }

        // Vilket fönster steget gäller, i ord.
        public string FonsterNamn() { return FTitel.Length > 0 ? "\"" + Kort(FTitel, 45) + "\"" + (FProcess.Length > 0 ? " (" + FProcess + ")" : "") : FProcess; }

        string UrklippText()
        {
            var t = "  \"" + Kort(Text, 60).Replace("\n", "⏎") + "\"";
            switch (Klipp)
            {
                case UrklippVal.Satt: return Sprak.S("Lägg i urklipp", "Copy to clipboard") + t;
                case UrklippVal.Klistra: return Sprak.S("Klistra in text", "Paste text") + t;
                case UrklippVal.Skriv: return Sprak.S("Skriv det som ligger i urklipp", "Type what is on the clipboard");
                case UrklippVal.Tom: return Sprak.S("Töm urklipp", "Clear the clipboard");
                default: return Sprak.S("Vänta tills det finns text i urklipp", "Wait until there is text on the clipboard") + (VantaMax > 0 ? Sprak.S("  ·  väntar högst ", "  ·  waits up to ") + (VantaMax / 1000.0).ToString("0.#") + " s" : "");
            }
        }

        string FonsterText()
        {
            var n = FonsterNamn();
            switch (Gor)
            {
                case FonsterVal.Vanta: n = Sprak.S("Vänta på fönstret ", "Wait for window ") + n; break;
                case FonsterVal.VantaBorta: n = Sprak.S("Vänta tills fönstret är borta: ", "Wait until window is gone: ") + n; break;
                case FonsterVal.Fram: n = Sprak.S("Lägg fönstret längst fram: ", "Bring window to front: ") + n; break;
                case FonsterVal.Flytta: n = Sprak.S("Flytta fönstret ", "Move window ") + n + Sprak.S(" till ", " to ") + X + ", " + Y + (Bredd > 0 && Hojd > 0 ? "  ·  " + Bredd + " × " + Hojd : ""); break;
                case FonsterVal.Minimera: n = Sprak.S("Minimera fönstret ", "Minimise window ") + n; break;
                case FonsterVal.Maximera: n = Sprak.S("Maximera fönstret ", "Maximise window ") + n; break;
                default: n = Sprak.S("Stäng fönstret ", "Close window ") + n; break;
            }
            return VantaMax > 0 ? n + Sprak.S("  ·  väntar högst ", "  ·  waits up to ") + (VantaMax / 1000.0).ToString("0.#") + " s" : n;
        }

        string BildVal()
        {
            var t = new[] { "", Sprak.S("  ·  flytta musen dit", "  ·  move the mouse there"), Sprak.S("  ·  klicka", "  ·  click"), Sprak.S("  ·  dubbelklicka", "  ·  double-click"), Sprak.S("  ·  högerklicka", "  ·  right-click") }[Inte ? 0 : (int)BildMus];
            if (VantaMax > 0) t += Sprak.S("  ·  väntar högst ", "  ·  waits up to ") + (VantaMax / 1000.0).ToString("0.#") + " s";
            return Omrade.IsEmpty ? t : t + Sprak.S("  ·  del av skärmen", "  ·  part of the screen");
        }

        string Plats()
        {
            var s = X + ", " + Y;
            if (HarFonster) s += Sprak.S("   i ", "   in ") + (FTitel.Length > 0 ? (FTitel.Length > 40 ? FTitel.Substring(0, 40) + "…" : FTitel) : FProcess);
            return s;
        }

        public static string KnappNamn(Knapp k)
        {
            switch (k)
            {
                case Knapp.Vanster: return Sprak.S("Vänsterklick", "Left button");
                case Knapp.Hoger: return Sprak.S("Högerklick", "Right button");
                case Knapp.Mitten: return Sprak.S("Mittenknapp", "Middle button");
                case Knapp.X1: return Sprak.S("Bakåtknapp", "Back button");
                default: return Sprak.S("Framåtknapp", "Forward button");
            }
        }

        public static string TangentNamn(int vk)
        {
            var k = (Keys)vk;
            switch (k)
            {
                case Keys.LControlKey: case Keys.RControlKey: case Keys.ControlKey: return "Ctrl";
                case Keys.LShiftKey: case Keys.RShiftKey: case Keys.ShiftKey: return Sprak.S("Skift", "Shift");
                case Keys.LMenu: return "Alt";
                case Keys.RMenu: return "AltGr";
                case Keys.LWin: case Keys.RWin: return "Win";
                case Keys.Return: return "Enter";
                case Keys.Space: return Sprak.S("Mellanslag", "Space");
                case Keys.Back: return Sprak.S("Backsteg", "Backspace");
                case Keys.Up: return Sprak.S("Pil upp", "Up");
                case Keys.Down: return Sprak.S("Pil ned", "Down");
                case Keys.Left: return Sprak.S("Pil vänster", "Left");
                case Keys.Right: return Sprak.S("Pil höger", "Right");
                case Keys.Delete: return "Delete";
                case Keys.Capital: return "Caps Lock";
                case Keys.Escape: return "Esc";
                case Keys.Next: return "PgDn";
                case Keys.Prior: return "PgUp";
            }
            if (vk >= 0x30 && vk <= 0x39) return ((char)vk).ToString();
            if (vk >= 0x41 && vk <= 0x5A) return ((char)vk).ToString();
            return k.ToString();
        }
    }

    // Ett helt makro med inställningar. Sparas som läsbar text, ett steg per rad (tabb mellan fälten).
    public class Makrot
    {
        public List<Steg> Steg = new List<Steg>();
        public int Upprepa = 1;          // 0 = tills du stoppar
        public double Hastighet = 1.0;   // 2 = dubbelt så snabbt
        public bool FoljFonster = true;  // klick räknas från fönstrets hörn om fönstret finns

        public string Mapp;              // där filen ligger, för makron som kör andra makron

        // Vad som är fel med ett block, eller null.
        public string BlockFel(out int rad)
        {
            Block(out rad); if (rad < 0) return null;
            var s = Steg[rad]; string t;
            if (s.ArOm) t = Sprak.S("OM på rad {0} saknar SLUT OM.", "IF on row {0} has no END IF.");
            else if (s.Typ == StegTyp.Upprepa) t = Sprak.S("UPPREPA på rad {0} saknar SLUT UPPREPA.", "REPEAT on row {0} has no END REPEAT.");
            else t = Sprak.S("{1} på rad {0} saknar sin början, eller så korsar den ett annat block. Ett OM måste ligga helt inuti eller helt utanför ett UPPREPA.", "{1} on row {0} has no beginning, or it crosses another block. An IF must be completely inside or completely outside a REPEAT.");
            return string.Format(t, rad + 1, s.Beskrivning());
        }

        public const string Huvud = "# Twinhand 1";

        // Sista steget som hör ihop med steget i: tryck och släpp av samma tangenter och knappar är en enhet
        // (annars skulle Ctrl+C steg för steg bli ett löst Ctrl och ett löst C). Hör inget ihop är det steget självt.
        public int SlutPaEnhet(int i)
        {
            var nere = new HashSet<string>();
            for (int j = i; j < Steg.Count; j++)
            {
                var s = Steg[j];
                string id = s.Typ == StegTyp.Tangent ? "t" + s.Vk : s.Typ == StegTyp.Musknapp ? "m" + s.Knapp : null;
                if (id != null) { if (s.Upp) nere.Remove(id); else nere.Add(id); }
                if (nere.Count == 0) return j;
            }
            return i;
        }

        // Vilket steg som körs efter steget i. sant = hur ett OM-steg föll ut. Kommer man fram till ANNARS är den första grenen klar.
        public int Nasta(int i, bool sant)
        {
            bool om = Steg[i].ArOm && !sant, annars = Steg[i].Typ == StegTyp.Annars;
            if (!om && !annars) return i + 1;
            int djup = 0;
            for (int j = i + 1; j < Steg.Count; j++)
            {
                var t = Steg[j].Typ;
                if (Steg[j].ArOm) djup++;
                else if (t == StegTyp.SlutOm) { if (djup == 0) return j + 1; djup--; }
                else if (t == StegTyp.Annars && djup == 0 && om) return j + 1;
            }
            return Steg.Count;
        }

        static bool Borjar(StegTyp t) { return t == StegTyp.OmBild || t == StegTyp.OmFarg || t == StegTyp.Upprepa; }
        static bool Slutar(StegTyp t) { return t == StegTyp.SlutOm || t == StegTyp.SlutUpprepa; }

        // Raden med UPPREPA som hör till SLUT UPPREPA på raden slut (-1 = finns inte med, till exempel när bara en del spelas).
        public int UpprepaStart(int slut)
        {
            int djup = 0;
            for (int j = slut - 1; j >= 0; j--)
            {
                if (Steg[j].Typ == StegTyp.SlutUpprepa) djup++;
                else if (Steg[j].Typ == StegTyp.Upprepa && djup-- == 0) return j;
            }
            return -1;
        }

        // Raderna som hör ihop (OM, ANNARS och SLUT OM, eller UPPREPA och SLUT UPPREPA), och raden som är fel om något
        // saknas eller om två block korsar varandra (-1 = inget fel).
        public List<int[]> Block(out int felRad)
        {
            var klara = new List<int[]>(); var oppna = new Stack<List<int>>(); felRad = -1;
            for (int i = 0; i < Steg.Count; i++)
            {
                var t = Steg[i].Typ;
                if (Borjar(t)) { oppna.Push(new List<int> { i }); continue; }
                if (t != StegTyp.Annars && !Slutar(t)) continue;
                var b = oppna.Count > 0 ? oppna.Peek() : null;
                bool passar = b != null && Steg[b[0]].ArOm == (t != StegTyp.SlutUpprepa) && (t != StegTyp.Annars || b.Count == 1);
                if (!passar) { if (felRad < 0) felRad = i; continue; }
                b.Add(i);
                if (Slutar(t)) { oppna.Pop(); klara.Add(b.ToArray()); }
            }
            if (oppna.Count > 0 && felRad < 0) felRad = oppna.Peek()[0];
            return klara;
        }

        // Hur långt in raden ska ritas i listan.
        public int Indrag(int rad)
        {
            int n = 0;
            for (int i = 0; i < rad; i++) { if (Borjar(Steg[i].Typ)) n++; else if (Slutar(Steg[i].Typ) && n > 0) n--; }
            return n > 0 && (Steg[rad].Typ == StegTyp.Annars || Slutar(Steg[rad].Typ)) ? n - 1 : n;
        }

        // Väntetiderna för ett varv, med upprepade delar räknade så många gånger som de körs.
        public double TotalTid
        {
            get
            {
                double tid = 0, ganger = 1; var fore = new Stack<double>();
                foreach (var s in Steg)
                {
                    tid += (s.Slumpad ? (s.Fordrojning + s.SlumpMax) / 2.0 : s.Fordrojning) * ganger; // slumpad paus: i snitt
                    if (s.Typ == StegTyp.Upprepa) { fore.Push(ganger); ganger *= s.Antal; }
                    else if (s.Typ == StegTyp.SlutUpprepa && fore.Count > 0) ganger = fore.Pop();
                }
                return tid;
            }
        }

        public void TaBortMusrorelser()
        {
            // Behåll väntetiden: lägg den på nästa steg.
            var ny = new List<Steg>(); int sparad = 0;
            foreach (var s in Steg)
            {
                if (s.Typ == StegTyp.Flytta) { sparad += s.Fordrojning; continue; }
                var k = s; if (k.Slumpad) k.SlumpMax += sparad; k.Fordrojning += sparad; sparad = 0; ny.Add(k);
            }
            Steg = ny;
        }

        static string Fly(string s) { return s.Replace("\\", "\\\\").Replace("\t", "\\t").Replace("\r", "").Replace("\n", "\\n"); }
        static string Avfly(string s)
        {
            var b = new StringBuilder();
            for (int i = 0; i < s.Length; i++)
            {
                if (s[i] == '\\' && i + 1 < s.Length) { i++; b.Append(s[i] == 't' ? '\t' : s[i] == 'n' ? '\n' : s[i]); }
                else b.Append(s[i]);
            }
            return b.ToString();
        }

        public string TillText()
        {
            var ci = CultureInfo.InvariantCulture; var b = new StringBuilder();
            b.Append(Huvud).Append('\n');
            b.Append("alternativ\tupprepa=").Append(Upprepa).Append("\thastighet=").Append(Hastighet.ToString(ci)).Append("\tfolj=").Append(FoljFonster ? 1 : 0).Append('\n');
            foreach (var s in Steg)
            {
                b.Append(s.Fordrojning).Append('\t');
                switch (s.Typ)
                {
                    case StegTyp.Tangent: b.Append("tangent\t").Append(s.Vk).Append('\t').Append(s.Scan).Append('\t').Append(s.Utokad ? 1 : 0).Append('\t').Append(s.Upp ? "upp" : "ned"); break;
                    case StegTyp.Musknapp: b.Append("knapp\t").Append(s.Knapp).Append('\t').Append(s.Upp ? "upp" : "ned").Append('\t').Append(s.X).Append('\t').Append(s.Y); break;
                    case StegTyp.Flytta: b.Append("flytta\t").Append(s.X).Append('\t').Append(s.Y); break;
                    case StegTyp.Hjul: b.Append("hjul\t").Append(s.Hjul).Append('\t').Append(s.Horisontell ? 1 : 0).Append('\t').Append(s.X).Append('\t').Append(s.Y); break;
                    case StegTyp.Text: b.Append("text\t").Append(Fly(s.Text)); break;
                    case StegTyp.HittaBild:
                    case StegTyp.OmBild:
                        b.Append(s.Typ == StegTyp.OmBild ? "ombild" : "hittabild").Append("\tskillnad=").Append(s.Tolerans).Append("\tvanta=").Append(s.VantaMax).Append("\tinte=").Append(s.Inte ? 1 : 0)
                         .Append("\tstoppa=").Append(s.StoppaOmMiss ? 1 : 0).Append("\tmus=").Append(s.BildMus);
                        if (!s.Omrade.IsEmpty) b.Append("\tomrade=").Append(s.Omrade.X).Append(',').Append(s.Omrade.Y).Append(',').Append(s.Omrade.Width).Append(',').Append(s.Omrade.Height);
                        b.Append("\tpng=").Append(Convert.ToBase64String(s.Bild.Png)); break;
                    case StegTyp.Annars: b.Append("annars"); break;
                    case StegTyp.SlutOm: b.Append("slutom"); break;
                    case StegTyp.Upprepa: b.Append("upprepa\t").Append(s.Antal); break;
                    case StegTyp.SlutUpprepa: b.Append("slutupprepa"); break;
                    case StegTyp.Oppna: b.Append("oppna\t").Append(Fly(s.Text)).Append('\t').Append(Fly(s.Argument)); break;
                    case StegTyp.Fonster:
                        b.Append("fonster\tgor=").Append(s.Gor).Append("\ttitel=").Append(Fly(s.FTitel)).Append("\tprogram=").Append(Fly(s.FProcess)).Append("\tvanta=").Append(s.VantaMax).Append("\tstoppa=").Append(s.StoppaOmMiss ? 1 : 0);
                        if (s.Gor == FonsterVal.Flytta) b.Append("\tplats=").Append(s.X).Append(',').Append(s.Y).Append(',').Append(s.Bredd).Append(',').Append(s.Hojd);
                        break;
                    case StegTyp.Urklipp: b.Append("urklipp\tgor=").Append(s.Klipp).Append("\tvanta=").Append(s.VantaMax).Append("\tstoppa=").Append(s.StoppaOmMiss ? 1 : 0).Append("\ttext=").Append(Fly(s.Text)); break;
                    case StegTyp.VantaFarg:
                    case StegTyp.OmFarg:
                        b.Append(s.Typ == StegTyp.OmFarg ? "omfarg" : "vantafarg").Append('\t').Append(s.X).Append('\t').Append(s.Y).Append('\t').Append(s.Farg.ToString("X6")).Append('\t').Append(s.Tolerans)
                         .Append('\t').Append(s.VantaMax).Append('\t').Append(s.Inte ? 1 : 0).Append('\t').Append(s.StoppaOmMiss ? 1 : 0); break;
                    case StegTyp.KorMakro: b.Append("kormakro\t").Append(s.Antal).Append('\t').Append(Fly(s.Text)); break;
                    default: b.Append("paus"); if (s.Slumpad) b.Append('\t').Append(s.SlumpMax); break;
                }
                if ((s.ArMus || s.ArFarg) && s.HarFonster)
                    b.Append("\tfonster\t").Append(Fly(s.FProcess)).Append('\t').Append(Fly(s.FKlass)).Append('\t').Append(Fly(s.FTitel)).Append('\t').Append(s.RelX).Append('\t').Append(s.RelY);
                b.Append('\n');
            }
            return b.ToString();
        }

        public static Makrot FranText(string text)
        {
            var m = new Makrot(); var ci = CultureInfo.InvariantCulture;
            var rader = text.Replace("\r", "").Split('\n');
            if (rader.Length == 0 || !rader[0].StartsWith("# Twinhand")) throw new InvalidDataException(Sprak.S("Filen är inte ett makro.", "The file is not a macro."));
            int nr = 0;
            foreach (var rad in rader.Skip(1))
            {
                nr++;
                if (rad.Trim().Length == 0 || rad.StartsWith("#")) continue;
                var f = rad.Split('\t');
                if (f[0] == "alternativ")
                {
                    foreach (var kv in f.Skip(1))
                    {
                        var d = kv.Split(new[] { '=' }, 2); if (d.Length < 2) continue;
                        if (d[0] == "upprepa") m.Upprepa = int.Parse(d[1], ci);
                        else if (d[0] == "hastighet") m.Hastighet = double.Parse(d[1], ci);
                        else if (d[0] == "folj") m.FoljFonster = d[1] == "1";
                    }
                    continue;
                }
                try
                {
                    var s = new Steg { Fordrojning = Math.Max(0, int.Parse(f[0], ci)) }; int i = 2;
                    switch (f[1])
                    {
                        case "tangent": s.Typ = StegTyp.Tangent; s.Vk = int.Parse(f[2]); s.Scan = int.Parse(f[3]); s.Utokad = f[4] == "1"; s.Upp = f[5] == "upp"; i = 6; break;
                        case "knapp": s.Typ = StegTyp.Musknapp; s.Knapp = (Knapp)Enum.Parse(typeof(Knapp), f[2]); s.Upp = f[3] == "upp"; s.X = int.Parse(f[4]); s.Y = int.Parse(f[5]); i = 6; break;
                        case "flytta": s.Typ = StegTyp.Flytta; s.X = int.Parse(f[2]); s.Y = int.Parse(f[3]); i = 4; break;
                        case "hjul": s.Typ = StegTyp.Hjul; s.Hjul = int.Parse(f[2]); s.Horisontell = f[3] == "1"; s.X = int.Parse(f[4]); s.Y = int.Parse(f[5]); i = 6; break;
                        case "text": s.Typ = StegTyp.Text; s.Text = f.Length > 2 ? Avfly(f[2]) : ""; i = 3; break;
                        case "paus": s.Typ = StegTyp.Paus; if (f.Length > 2) { s.SlumpMax = int.Parse(f[2], ci); i = 3; } break;
                        case "omfarg": case "vantafarg":
                            s.Typ = f[1] == "omfarg" ? StegTyp.OmFarg : StegTyp.VantaFarg; s.X = int.Parse(f[2], ci); s.Y = int.Parse(f[3], ci);
                            if (!Twinhand.Steg.LasFarg(f[4], out s.Farg)) throw new InvalidDataException(f[4]);
                            s.Tolerans = int.Parse(f[5], ci); s.VantaMax = int.Parse(f[6], ci); s.Inte = f[7] == "1"; s.StoppaOmMiss = f[8] == "1"; i = 9; break;
                        case "kormakro": s.Typ = StegTyp.KorMakro; s.Antal = Math.Max(1, int.Parse(f[2], ci)); s.Text = Avfly(f[3]); i = f.Length; break;
                        case "urklipp":
                            s.Typ = StegTyp.Urklipp;
                            foreach (var kv in f.Skip(2))
                            {
                                var d = kv.Split(new[] { '=' }, 2); if (d.Length < 2) continue;
                                switch (d[0])
                                {
                                    case "gor": s.Klipp = (UrklippVal)Enum.Parse(typeof(UrklippVal), d[1]); break;
                                    case "vanta": s.VantaMax = int.Parse(d[1], ci); break;
                                    case "stoppa": s.StoppaOmMiss = d[1] == "1"; break;
                                    case "text": s.Text = Avfly(d[1]); break;
                                }
                            }
                            i = f.Length; break;
                        case "annars": s.Typ = StegTyp.Annars; break;
                        case "slutom": s.Typ = StegTyp.SlutOm; break;
                        case "upprepa": s.Typ = StegTyp.Upprepa; s.Antal = Math.Max(1, int.Parse(f[2], ci)); i = 3; break;
                        case "slutupprepa": s.Typ = StegTyp.SlutUpprepa; break;
                        case "oppna": s.Typ = StegTyp.Oppna; s.Text = Avfly(f[2]); s.Argument = f.Length > 3 ? Avfly(f[3]) : ""; i = f.Length; break;
                        case "fonster":
                            s.Typ = StegTyp.Fonster;
                            foreach (var kv in f.Skip(2))
                            {
                                var d = kv.Split(new[] { '=' }, 2); if (d.Length < 2) continue;
                                switch (d[0])
                                {
                                    case "gor": s.Gor = (FonsterVal)Enum.Parse(typeof(FonsterVal), d[1]); break;
                                    case "titel": s.FTitel = Avfly(d[1]); break;
                                    case "program": s.FProcess = Avfly(d[1]); break;
                                    case "vanta": s.VantaMax = int.Parse(d[1], ci); break;
                                    case "stoppa": s.StoppaOmMiss = d[1] == "1"; break;
                                    case "plats": var pl = d[1].Split(',').Select(v => int.Parse(v, ci)).ToArray(); s.X = pl[0]; s.Y = pl[1]; s.Bredd = pl[2]; s.Hojd = pl[3]; break;
                                }
                            }
                            if (s.FTitel.Trim().Length == 0 && s.FProcess.Trim().Length == 0) throw new InvalidDataException(Sprak.S("fönstret saknas", "the window is missing"));
                            i = f.Length; break;
                        case "hittabild": case "ombild":
                            s.Typ = f[1] == "ombild" ? StegTyp.OmBild : StegTyp.HittaBild;
                            foreach (var kv in f.Skip(2))
                            {
                                var d = kv.Split(new[] { '=' }, 2); if (d.Length < 2) continue;
                                switch (d[0])
                                {
                                    case "skillnad": s.Tolerans = int.Parse(d[1], ci); break;
                                    case "vanta": s.VantaMax = int.Parse(d[1], ci); break;
                                    case "inte": s.Inte = d[1] == "1"; break;
                                    case "stoppa": s.StoppaOmMiss = d[1] == "1"; break;
                                    case "mus": s.BildMus = (BildMus)Enum.Parse(typeof(BildMus), d[1]); break;
                                    case "omrade": var o = d[1].Split(',').Select(v => int.Parse(v, ci)).ToArray(); s.Omrade = new System.Drawing.Rectangle(o[0], o[1], o[2], o[3]); break;
                                    case "png": s.Bild = new BildMall(Convert.FromBase64String(d[1])); break;
                                }
                            }
                            if (s.Bild == null) throw new InvalidDataException(Sprak.S("bilden saknas", "the image is missing"));
                            i = f.Length; break;
                        default: throw new InvalidDataException(f[1]);
                    }
                    if (f.Length >= i + 6 && f[i] == "fonster")
                    {
                        s.HarFonster = true; s.FProcess = Avfly(f[i + 1]); s.FKlass = Avfly(f[i + 2]); s.FTitel = Avfly(f[i + 3]);
                        s.RelX = int.Parse(f[i + 4]); s.RelY = int.Parse(f[i + 5]);
                    }
                    m.Steg.Add(s);
                }
                catch (Exception e)
                {
                    throw new InvalidDataException(Sprak.S("Rad ", "Line ") + (nr + 1) + Sprak.S(" går inte att läsa: ", " cannot be read: ") + e.Message);
                }
            }
            return m;
        }

        public void Spara(string fil) { File.WriteAllText(fil, TillText(), new UTF8Encoding(false)); Mapp = Path.GetDirectoryName(Path.GetFullPath(fil)); }
        public static Makrot Oppna(string fil) { var m = FranText(File.ReadAllText(fil, Encoding.UTF8)); m.Mapp = Path.GetDirectoryName(Path.GetFullPath(fil)); return m; }
    }
}
