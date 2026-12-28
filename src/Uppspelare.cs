using System;
using System.Collections.Generic;
using System.Threading;

namespace Twinhand
{
    // Spelar upp ett makro på en egen tråd med SendInput. Allt som trycktes ned släpps alltid när uppspelningen slutar.
    public class Uppspelare
    {
        Thread trad;
        volatile bool stopp, paus, letar, vantarFonster, vantarUrklipp, vantarFarg;
        volatile string delmakro;
        readonly Dictionary<string, Makrot> makron = new Dictionary<string, Makrot>(StringComparer.OrdinalIgnoreCase); // andra makron som körs, inlästa innan något spelas
        readonly Random slump = new Random();
        Skarm skarm;
        long egenPlats = long.MinValue; // senaste platsen makrot flyttade musen till
        readonly HashSet<int> nereTangenter = new HashSet<int>();
        readonly HashSet<Knapp> nereKnappar = new HashSet<Knapp>();
        readonly Dictionary<string, IntPtr> fonsterCache = new Dictionary<string, IntPtr>();
        readonly Dictionary<string, int> missTid = new Dictionary<string, int>();

        public bool Spelar { get { return trad != null && trad.IsAlive; } }
        public int Upprepa { get; private set; }
        public int AntalSteg { get; private set; }
        public bool Pausad { get { return paus && !stopp && Spelar; } }
        public bool Letar { get { return letar; } }              // väntar på en bild
        public bool VantarFonster { get { return vantarFonster; } }
        public bool VantarUrklipp { get { return vantarUrklipp; } }
        public bool VantarFarg { get { return vantarFarg; } }
        public string Delmakro { get { return delmakro; } }      // namnet på makrot som körs inuti det här, annars null
        public bool SenasteVillkor { get; private set; }         // hur det senaste OM-steget föll ut
        public event Action<int, int> Framsteg;     // steg, varv (från 1)
        public event Action<bool, string> Klar;     // stoppad av användaren, felmeddelande (null = inget fel)

        public void Starta(Makrot m)
        {
            if (Spelar) return;
            var kopia = new Makrot { Upprepa = m.Upprepa, Hastighet = m.Hastighet <= 0 ? 1 : m.Hastighet, FoljFonster = m.FoljFonster, Mapp = m.Mapp };
            foreach (var s in m.Steg) kopia.Steg.Add(s.Kopia());
            stopp = paus = false; Upprepa = kopia.Upprepa; AntalSteg = kopia.Steg.Count;
            trad = new Thread(() => { VantaPaStart(); Kor(kopia); }) { IsBackground = true, Name = "Uppspelning" };
            trad.SetApartmentState(ApartmentState.STA); // att öppna filer och webbsidor går genom Utforskarens tillägg, som kräver det
            trad.Start();
        }

        public void Stoppa() { stopp = true; }
        public void Pausa() { paus = true; }
        public void Fortsatt() { paus = false; }

        static long Plats(int x, int y) { return ((long)x << 32) ^ (uint)y; }
        public bool ArEgenPlats(int x, int y) { return Interlocked.Read(ref egenPlats) == Plats(x, y); }

        // Kortkommandot som startade ska hinna släppas och fokus hinna tillbaka till programmet man var i.
        void VantaPaStart()
        {
            var senast = DateTime.UtcNow.AddSeconds(2);
            Thread.Sleep(150);
            while (!stopp && DateTime.UtcNow < senast && (Nere(0x10) || Nere(0x11) || Nere(0x12))) Thread.Sleep(15);
        }

        // Kör direkt på den aktuella tråden (används av självtestet).
        public bool KorNu(Makrot m) { stopp = paus = false; return Kor(m); }

        bool Kor(Makrot m)
        {
            string fel = null;
            try
            {
                fonsterCache.Clear(); missTid.Clear(); makron.Clear();
                LasMakron(m, new List<string>());
                for (int varv = 1; !stopp && (m.Upprepa == 0 || varv <= m.Upprepa); varv++)
                {
                    var varvtid = System.Diagnostics.Stopwatch.StartNew();
                    SpelaVarv(m, varv, true);
                    if (m.Upprepa == 0 && varvtid.ElapsedMilliseconds < 10) Vanta(10); // ett tomt makro i oändlig loop får inte låsa datorn
                }
            }
            catch (Exception e) { fel = e.Message; }
            finally { letar = vantarFonster = vantarUrklipp = vantarFarg = false; delmakro = null; SlappAllt(); if (skarm != null) { skarm.Dispose(); skarm = null; } }
            var k = Klar; if (k != null) k(stopp, fel);
            return fel == null;
        }

        void SpelaVarv(Makrot m, int varv, bool huvud)
        {
            var kvar = new Dictionary<int, int>(); // varv kvar för varje UPPREPA, räknat med det som pågår
            for (int i = 0; i < m.Steg.Count && !stopp; )
            {
                var a = Framsteg; if (huvud && a != null) a(i, varv);
                Vanta(m.Steg[i].Vantetid(slump) / m.Hastighet);
                if (stopp) break;
                bool sant = true;
                if (m.Steg[i].ArBild) SenasteVillkor = sant = LetaBild(m.Steg[i]);
                else if (m.Steg[i].ArFarg) SenasteVillkor = sant = LetaFarg(m.Steg[i], m.FoljFonster);
                else if (m.Steg[i].Typ == StegTyp.KorMakro) KorMakro(m.Steg[i], m.Mapp);
                else Utfor(m.Steg[i], m.FoljFonster);
                if (stopp) break;
                if (m.Steg[i].Typ == StegTyp.Upprepa) kvar[i] = m.Steg[i].Antal;
                else if (m.Steg[i].Typ == StegTyp.SlutUpprepa)
                {
                    int start = m.UpprepaStart(i), n;
                    if (start >= 0 && kvar.TryGetValue(start, out n) && n > 1) { kvar[start] = n - 1; i = start + 1; continue; }
                }
                i = m.Nasta(i, sant);
            }
        }

        // Var makrofilen finns. Ligger den inte kvar där den låg provas samma namn i mappen bredvid makrot som kör den.
        static string Makrofil(string namn, string mapp)
        {
            namn = Environment.ExpandEnvironmentVariables(namn);
            try
            {
                var fil = System.IO.Path.GetFullPath(System.IO.Path.Combine(mapp ?? "", namn));
                if (System.IO.File.Exists(fil) || mapp == null) return fil;
                var bredvid = System.IO.Path.Combine(mapp, System.IO.Path.GetFileName(namn));
                return System.IO.File.Exists(bredvid) ? bredvid : fil;
            }
            catch (Exception e) { if (e is ArgumentException || e is NotSupportedException || e is System.IO.PathTooLongException) return namn; throw; }
        }

        // Läser in alla makron som ska köras innan något spelas, så att ett fel inte upptäcks mitt i. vag = makrona som just nu kör varandra.
        void LasMakron(Makrot m, List<string> vag)
        {
            foreach (var s in m.Steg)
            {
                if (s.Typ != StegTyp.KorMakro) continue;
                var fil = Makrofil(s.Text, m.Mapp); var namn = System.IO.Path.GetFileNameWithoutExtension(s.Text);
                if (vag.Exists(v => string.Equals(v, fil, StringComparison.OrdinalIgnoreCase))) throw new InvalidOperationException(string.Format(Sprak.S("Makrot \"{0}\" kör sig självt, direkt eller genom ett annat makro. Då skulle det aldrig ta slut.", "The macro \"{0}\" runs itself, directly or through another macro. It would never end."), namn));
                if (makron.ContainsKey(fil)) continue;
                Makrot del; int rad;
                try { del = Makrot.Oppna(fil); }
                catch (Exception e) { throw new InvalidOperationException(string.Format(Sprak.S("Rad {0}: makrot \"{1}\" gick inte att öppna. ", "Row {0}: the macro \"{1}\" could not be opened. "), s.Rad, namn) + e.Message); }
                var fel = del.BlockFel(out rad); if (fel != null) throw new InvalidOperationException(namn + ": " + fel);
                for (int i = 0; i < del.Steg.Count; i++) del.Steg[i].Rad = i + 1;
                if (!(del.Hastighet > 0)) del.Hastighet = 1;
                vag.Add(fil); LasMakron(del, vag); vag.RemoveAt(vag.Count - 1);
                makron[fil] = del;
            }
        }

        void KorMakro(Steg s, string mapp)
        {
            var m = makron[Makrofil(s.Text, mapp)]; var utanfor = delmakro; var namn = System.IO.Path.GetFileNameWithoutExtension(s.Text);
            delmakro = namn;
            try { for (int n = 0; n < s.Antal && !stopp; n++) SpelaVarv(m, n + 1, false); }
            catch (Exception e) { throw new InvalidOperationException(namn + ": " + e.Message); }
            delmakro = utanfor;
        }

        // Om punkten har stegets färg just nu. nu = färgen som är där, -1 om punkten ligger utanför skärmen.
        public bool FargNu(Steg s, bool folj, out int nu)
        {
            var p = Position(s, folj); nu = -1;
            if (!Skarm.Hela.Contains(p.X, p.Y)) return false;
            using (var b = Skarm.Fota(new System.Drawing.Rectangle(p.X, p.Y, 1, 1))) nu = b.GetPixel(0, 0).ToArgb() & 0xFFFFFF;
            return BildMall.Lika(nu, s.Farg, s.Tolerans);
        }

        bool LetaFarg(Steg s, bool folj)
        {
            var slut = DateTime.UtcNow.AddMilliseconds(s.VantaMax); bool sant = false; int nu = -1;
            vantarFarg = true;
            while (!stopp)
            {
                sant = FargNu(s, folj, out nu) != s.Inte;
                if (sant || DateTime.UtcNow >= slut) break;
                slut += Vanta(40);
            }
            vantarFarg = false;
            if (!sant && !stopp && s.Typ == StegTyp.VantaFarg && s.StoppaOmMiss)
                throw new InvalidOperationException(string.Format(Sprak.S("Rad {0}: färgen blev inte rätt i tid, så makrot stoppades.", "Row {0}: the colour did not become right in time, so the macro was stopped."), s.Rad) + (nu < 0 ? Sprak.S(" Punkten ligger utanför skärmen.", " The point is outside the screen.") : Sprak.S(" Punkten är nu ", " The point is now ") + Steg.FargNamn(nu) + "."));
            return sant;
        }

        // Letar tills bilden finns (eller är borta, för "INTE") eller tiden är slut. Tiden står stilla under paus.
        bool LetaBild(Steg s)
        {
            if (skarm == null) skarm = new Skarm();
            var slut = DateTime.UtcNow.AddMilliseconds(s.VantaMax);
            System.Drawing.Rectangle? r = null; bool sant = false;
            letar = true;
            while (!stopp)
            {
                r = skarm.Hitta(s.Bild, s.Tolerans, s.Omrade); sant = r.HasValue != s.Inte;
                if (sant || DateTime.UtcNow >= slut) break;
                slut += Vanta(80);
            }
            letar = false;
            if (stopp) return sant;
            if (!sant && s.Typ == StegTyp.HittaBild && s.StoppaOmMiss)
                throw new InvalidOperationException(string.Format(Sprak.S("Bilden på rad {0} hittades inte på skärmen, så makrot stoppades.", "The image on row {0} was not found on the screen, so the macro was stopped."), s.Rad));
            if (r.HasValue && !s.Inte && s.BildMus != BildMus.Inget)
            {
                var plats = new Steg { Typ = StegTyp.Flytta, X = r.Value.X + r.Value.Width / 2, Y = r.Value.Y + r.Value.Height / 2 };
                Utfor(plats, false);
                if (s.BildMus != BildMus.Flytta)
                {
                    plats.Typ = StegTyp.Musknapp; plats.Knapp = s.BildMus == BildMus.Hogerklicka ? Knapp.Hoger : Knapp.Vanster;
                    for (int n = s.BildMus == BildMus.Dubbelklicka ? 2 : 1; n > 0 && !stopp; n--)
                    {
                        Vanta(40); if (stopp) break;
                        plats.Upp = false; Utfor(plats, false); Thread.Sleep(40); plats.Upp = true; Utfor(plats, false);
                    }
                }
            }
            return sant;
        }

        // Väntar in fönstret (eller att det försvinner) och gör det som är valt. Tiden står stilla under paus.
        void GorFonster(Steg s)
        {
            var slut = DateTime.UtcNow.AddMilliseconds(s.VantaMax);
            IntPtr h = IntPtr.Zero; bool klart = false;
            vantarFonster = true;
            while (!stopp)
            {
                h = Fonster.Hitta(s.FTitel, s.FProcess); klart = (h != IntPtr.Zero) != (s.Gor == FonsterVal.VantaBorta);
                if (klart || DateTime.UtcNow >= slut) break;
                slut += Vanta(100);
            }
            vantarFonster = false;
            if (stopp) return;
            string fel = klart ? null : s.Gor == FonsterVal.VantaBorta ? Sprak.S("Rad {0}: fönstret {1} finns fortfarande kvar, så makrot stoppades.", "Row {0}: the window {1} is still there, so the macro was stopped.")
                : Sprak.S("Rad {0}: fönstret {1} hittades inte, så makrot stoppades.", "Row {0}: the window {1} was not found, so the macro was stopped.");
            if (klart)
                switch (s.Gor)
                {
                    case FonsterVal.Fram:
                        // Kommer det inte fram skulle nästa text eller klick hamna i fel program.
                        for (int n = 0; n < 10 && !stopp && !Fonster.ArForst(h); n++) { Fonster.LaggForst(h); Vanta(100); }
                        if (!stopp && !Fonster.ArForst(h)) fel = Sprak.S("Rad {0}: Windows lät inte fönstret {1} läggas längst fram, så makrot stoppades.", "Row {0}: Windows did not allow the window {1} to be brought to the front, so the macro was stopped.");
                        break;
                    case FonsterVal.Flytta: Fonster.Flytta(h, s.X, s.Y, s.Bredd, s.Hojd); break;
                    case FonsterVal.Minimera: Fonster.Minimera(h); break;
                    case FonsterVal.Maximera: Fonster.Maximera(h); break;
                    case FonsterVal.Stang: Fonster.Stang(h); break;
                }
            if (fel != null && s.StoppaOmMiss && !stopp) throw new InvalidOperationException(string.Format(fel, s.Rad, s.FonsterNamn()));
        }

        void SkrivTecken(string text)
        {
            foreach (var c in text)
            {
                while (paus && !stopp) VantaUtPaus();
                if (stopp) break;
                if (c == '\n') { Win32.Tangent(0x0D, 0x1C, false, false); Win32.Tangent(0x0D, 0x1C, false, true); }
                else if (c == '\t') { Win32.Tangent(0x09, 0x0F, false, false); Win32.Tangent(0x09, 0x0F, false, true); }
                else { Win32.Tecken(c, false); Win32.Tecken(c, true); }
                Thread.Sleep(4);
            }
        }

        void GorUrklipp(Steg s)
        {
            switch (s.Klipp)
            {
                case UrklippVal.Satt: Urklipp.Satt(s.Text); break;
                case UrklippVal.Tom: Urklipp.Tom(); break;
                case UrklippVal.Skriv: SkrivTecken(Urklipp.Hamta().Replace("\r", "")); break;
                case UrklippVal.Klistra:
                    Urklipp.Satt(s.Text);
                    Vanta(30); if (stopp) break;
                    foreach (var t in new[] { new[] { 0xA2, 0 }, new[] { 0x56, 0 }, new[] { 0x56, 1 }, new[] { 0xA2, 1 } })
                        Utfor(new Steg { Typ = StegTyp.Tangent, Vk = t[0], Scan = (int)Win32.MapVirtualKey((uint)t[0], 0), Upp = t[1] == 1 }, false);
                    Vanta(150); // programmet hämtar texten först när det hinner, så nästa steg får inte byta ut den direkt
                    break;
                case UrklippVal.Vanta:
                    var slut = DateTime.UtcNow.AddMilliseconds(s.VantaMax); bool finns = false;
                    vantarUrklipp = true;
                    while (!stopp && !(finns = Urklipp.HarText) && DateTime.UtcNow < slut) slut += Vanta(50);
                    vantarUrklipp = false;
                    if (!finns && !stopp && s.StoppaOmMiss) throw new InvalidOperationException(string.Format(Sprak.S("Rad {0}: det kom ingen text i urklipp, så makrot stoppades.", "Row {0}: no text appeared on the clipboard, so the macro was stopped."), s.Rad));
                    break;
            }
        }

        // Öppnar ett program, en fil, en mapp eller en webbsida, precis som när man dubbelklickar på den.
        public static void Oppna(string vad, string argument)
        {
            vad = Environment.ExpandEnvironmentVariables((vad ?? "").Trim().Trim('"'));
            if (vad.StartsWith("www.", StringComparison.OrdinalIgnoreCase)) vad = "https://" + vad;
            var i = new System.Diagnostics.ProcessStartInfo(vad, Environment.ExpandEnvironmentVariables(argument ?? "")) { UseShellExecute = true };
            try { if (System.IO.Path.IsPathRooted(vad) && System.IO.File.Exists(vad)) i.WorkingDirectory = System.IO.Path.GetDirectoryName(vad); } catch (ArgumentException) { }
            using (System.Diagnostics.Process.Start(i)) { }
        }

        // Returnerar hur länge det var pausat.
        TimeSpan Vanta(double ms)
        {
            var pausat = TimeSpan.Zero;
            var slut = DateTime.UtcNow.AddMilliseconds(ms);
            while (!stopp)
            {
                if (paus) { var p = VantaUtPaus(); slut += p; pausat += p; }
                var kvar = (slut - DateTime.UtcNow).TotalMilliseconds;
                if (kvar <= 0) break;
                Thread.Sleep((int)Math.Min(kvar, 25));
            }
            return pausat;
        }

        // Står still tills användaren fortsätter eller stoppar. Under pausen hålls inget nere, så att mus och tangentbord är användarens.
        TimeSpan VantaUtPaus()
        {
            var start = DateTime.UtcNow;
            var hallna = new List<int>();
            foreach (var vk in nereTangenter) if (ArModifierare(vk)) hallna.Add(vk);
            SlappAllt();
            while (paus && !stopp) Thread.Sleep(15);
            // Kortkommandot som fortsätter (Ctrl+Skift+Alt+P) ska hinna släppas, annars blandas det med makrots tangenter.
            var senast = DateTime.UtcNow.AddSeconds(2);
            while (!stopp && !paus && DateTime.UtcNow < senast && (Nere(0x10) || Nere(0x11) || Nere(0x12))) Thread.Sleep(15);
            if (!stopp)
                foreach (var vk in hallna) { Win32.Tangent((ushort)vk, (ushort)Win32.MapVirtualKey((uint)vk, 0), vk == 0xA3 || vk == 0xA5 || vk == 0x5B || vk == 0x5C, false); nereTangenter.Add(vk); }
            return DateTime.UtcNow - start;
        }

        static bool Nere(int vk) { return (Win32.GetAsyncKeyState(vk) & 0x8000) != 0; }
        static bool ArModifierare(int vk) { return (vk >= 0x10 && vk <= 0x12) || (vk >= 0xA0 && vk <= 0xA5) || vk == 0x5B || vk == 0x5C; }

        void Utfor(Steg s, bool folj)
        {
            switch (s.Typ)
            {
                case StegTyp.Tangent:
                    Win32.Tangent((ushort)s.Vk, (ushort)s.Scan, s.Utokad, s.Upp);
                    if (s.Upp) nereTangenter.Remove(s.Vk); else nereTangenter.Add(s.Vk);
                    break;
                case StegTyp.Fonster: GorFonster(s); break;
                case StegTyp.Urklipp: GorUrklipp(s); break;
                case StegTyp.Oppna:
                    try { Oppna(s.Text, s.Argument); }
                    catch (Exception e) { throw new InvalidOperationException(string.Format(Sprak.S("Rad {0}: det gick inte att öppna {1}. ", "Row {0}: could not open {1}. "), s.Rad, s.Text) + e.Message); }
                    break;
                case StegTyp.Text: SkrivTecken(s.Text); break;
                case StegTyp.Flytta:
                case StegTyp.Musknapp:
                case StegTyp.Hjul:
                    var p = Position(s, folj);
                    Interlocked.Exchange(ref egenPlats, Plats(p.X, p.Y));
                    Win32.SetCursorPos(p.X, p.Y);
                    if (s.Typ == StegTyp.Musknapp)
                    {
                        uint data = 0;
                        Win32.Mus(Flaggor(s.Knapp, s.Upp, out data), data);
                        if (s.Upp) nereKnappar.Remove(s.Knapp); else nereKnappar.Add(s.Knapp);
                    }
                    else if (s.Typ == StegTyp.Hjul)
                        Win32.Mus(s.Horisontell ? Win32.MOUSEEVENTF_HWHEEL : Win32.MOUSEEVENTF_WHEEL, unchecked((uint)s.Hjul));
                    break;
            }
        }

        static uint Flaggor(Knapp k, bool upp, out uint data)
        {
            data = 0;
            switch (k)
            {
                case Knapp.Vanster: return upp ? Win32.MOUSEEVENTF_LEFTUP : Win32.MOUSEEVENTF_LEFTDOWN;
                case Knapp.Hoger: return upp ? Win32.MOUSEEVENTF_RIGHTUP : Win32.MOUSEEVENTF_RIGHTDOWN;
                case Knapp.Mitten: return upp ? Win32.MOUSEEVENTF_MIDDLEUP : Win32.MOUSEEVENTF_MIDDLEDOWN;
                default: data = k == Knapp.X1 ? 1u : 2u; return upp ? Win32.MOUSEEVENTF_XUP : Win32.MOUSEEVENTF_XDOWN;
            }
        }

        // Klick som följer fönstret: finns samma program och fönster kvar räknas platsen från fönstrets hörn.
        Win32.POINT Position(Steg s, bool folj)
        {
            if (folj && s.HarFonster)
            {
                var h = HittaFonster(s);
                Win32.RECT r;
                if (h != IntPtr.Zero && !Win32.IsIconic(h) && Win32.GetWindowRect(h, out r))
                    return new Win32.POINT(r.Left + s.RelX, r.Top + s.RelY);
            }
            return new Win32.POINT(s.X, s.Y);
        }

        IntPtr HittaFonster(Steg s)
        {
            string nyckel = s.FProcess + "|" + s.FKlass + "|" + s.FTitel;
            IntPtr h;
            if (fonsterCache.TryGetValue(nyckel, out h))
            {
                if (h != IntPtr.Zero && Win32.IsWindow(h) && Win32.IsWindowVisible(h)) return h;
                int t; if (h == IntPtr.Zero && missTid.TryGetValue(nyckel, out t) && Environment.TickCount - t < 1000) return h;
            }
            IntPtr exakt = IntPtr.Zero, liknande = IntPtr.Zero;
            Win32.EnumWindows(delegate(IntPtr f, IntPtr l)
            {
                if (!Win32.IsWindowVisible(f) || Win32.Klass(f) != s.FKlass) return true;
                if (!string.Equals(Win32.ProcessNamn(f), s.FProcess, StringComparison.OrdinalIgnoreCase)) return true;
                if (Win32.Titel(f) == s.FTitel) { exakt = f; return false; }
                if (liknande == IntPtr.Zero) liknande = f;
                return true;
            }, IntPtr.Zero);
            h = exakt != IntPtr.Zero ? exakt : liknande;
            fonsterCache[nyckel] = h; if (h == IntPtr.Zero) missTid[nyckel] = Environment.TickCount;
            return h;
        }

        void SlappAllt()
        {
            foreach (var vk in nereTangenter) Win32.Tangent((ushort)vk, (ushort)Win32.MapVirtualKey((uint)vk, 0), false, true);
            nereTangenter.Clear();
            foreach (var k in nereKnappar) { uint d; Win32.Mus(Flaggor(k, true, out d), d); }
            nereKnappar.Clear();
        }
    }
}
