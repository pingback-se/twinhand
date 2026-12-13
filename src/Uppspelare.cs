using System;
using System.Collections.Generic;
using System.Threading;

namespace Twinhand
{
    // Spelar upp ett makro på en egen tråd med SendInput. Allt som trycktes ned släpps alltid när uppspelningen slutar.
    public class Uppspelare
    {
        Thread trad;
        volatile bool stopp;
        readonly HashSet<int> nereTangenter = new HashSet<int>();
        readonly HashSet<Knapp> nereKnappar = new HashSet<Knapp>();
        readonly Dictionary<string, IntPtr> fonsterCache = new Dictionary<string, IntPtr>();
        readonly Dictionary<string, int> missTid = new Dictionary<string, int>();

        public bool Spelar { get { return trad != null && trad.IsAlive; } }
        public event Action<int, int> Framsteg;     // steg, varv (från 1)
        public event Action<bool, string> Klar;     // stoppad av användaren, felmeddelande (null = inget fel)

        public void Starta(Makrot m)
        {
            if (Spelar) return;
            var kopia = new Makrot { Upprepa = m.Upprepa, Hastighet = m.Hastighet <= 0 ? 1 : m.Hastighet, FoljFonster = m.FoljFonster };
            foreach (var s in m.Steg) kopia.Steg.Add(s.Kopia());
            stopp = false;
            trad = new Thread(() => Kor(kopia)) { IsBackground = true, Name = "Uppspelning" };
            trad.Start();
        }

        public void Stoppa() { stopp = true; }

        // Kör direkt på den aktuella tråden (används av självtestet).
        public bool KorNu(Makrot m) { stopp = false; return Kor(m); }

        bool Kor(Makrot m)
        {
            string fel = null;
            try
            {
                fonsterCache.Clear(); missTid.Clear();
                for (int varv = 1; !stopp && (m.Upprepa == 0 || varv <= m.Upprepa); varv++)
                {
                    for (int i = 0; i < m.Steg.Count && !stopp; i++)
                    {
                        var a = Framsteg; if (a != null) a(i, varv);
                        Vanta(m.Steg[i].Fordrojning / m.Hastighet);
                        if (stopp) break;
                        Utfor(m.Steg[i], m.FoljFonster);
                    }
                    if (m.Upprepa == 0 && m.TotalTid < 10) Vanta(10); // ett tomt makro i oändlig loop får inte låsa datorn
                }
            }
            catch (Exception e) { fel = e.Message; }
            finally { SlappAllt(); }
            var k = Klar; if (k != null) k(stopp, fel);
            return fel == null;
        }

        void Vanta(double ms)
        {
            var slut = DateTime.UtcNow.AddMilliseconds(ms);
            while (!stopp)
            {
                var kvar = (slut - DateTime.UtcNow).TotalMilliseconds;
                if (kvar <= 0) break;
                Thread.Sleep((int)Math.Min(kvar, 25));
            }
        }

        void Utfor(Steg s, bool folj)
        {
            switch (s.Typ)
            {
                case StegTyp.Tangent:
                    Win32.Tangent((ushort)s.Vk, (ushort)s.Scan, s.Utokad, s.Upp);
                    if (s.Upp) nereTangenter.Remove(s.Vk); else nereTangenter.Add(s.Vk);
                    break;
                case StegTyp.Text:
                    foreach (var c in s.Text)
                    {
                        if (stopp) break;
                        if (c == '\n') { Win32.Tangent(0x0D, 0x1C, false, false); Win32.Tangent(0x0D, 0x1C, false, true); }
                        else if (c == '\t') { Win32.Tangent(0x09, 0x0F, false, false); Win32.Tangent(0x09, 0x0F, false, true); }
                        else { Win32.Tecken(c, false); Win32.Tecken(c, true); }
                        Thread.Sleep(4);
                    }
                    break;
                case StegTyp.Flytta:
                case StegTyp.Musknapp:
                case StegTyp.Hjul:
                    var p = Position(s, folj);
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
