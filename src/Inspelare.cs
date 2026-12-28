using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;

namespace Twinhand
{
    // Spelar in tangentbord och mus med Windows krokar (WH_KEYBOARD_LL / WH_MOUSE_LL).
    // Krokarna måste installeras från en tråd med meddelandeloop (gränssnittstråden).
    public class Inspelare : IDisposable
    {
        IntPtr tangKrok = IntPtr.Zero, musKrok = IntPtr.Zero;
        readonly Win32.KrokProc tangProc, musProc; // hålls kvar så att skräpsamlaren inte tar dem
        readonly List<Steg> steg = new List<Steg>();
        int senast;                         // Environment.TickCount för förra händelsen
        int senastFlytt; int fx = int.MinValue, fy = int.MinValue;
        readonly HashSet<int> nereVidStart = new HashSet<int>();
        readonly HashSet<int> nere = new HashSet<int>();
        readonly uint egenPid = (uint)System.Diagnostics.Process.GetCurrentProcess().Id;

        public volatile bool Fryst; // sant = inget mer spelas in (stoppet är på väg)
        public bool MedMusrorelser = true;
        public int MinstaFlyttMs = 15;
        public bool Spelar { get { return tangKrok != IntPtr.Zero; } }
        public int Antal { get { return steg.Count; } }
        public event Action Andrat;

        public Inspelare() { tangProc = TangentKrok; musProc = MusKrok; }

        public void Starta()
        {
            if (Spelar) return;
            Fryst = false; steg.Clear(); nere.Clear(); nereVidStart.Clear(); fx = fy = int.MinValue;
            // Tangenter som redan är nere (t.ex. kortkommandot som startade inspelningen) ska inte ge "släpp"-steg.
            for (int vk = 1; vk < 256; vk++) if ((Win32.GetAsyncKeyState(vk) & 0x8000) != 0) nereVidStart.Add(vk);
            senast = senastFlytt = Environment.TickCount;
            var mod = Win32.GetModuleHandle(null);
            tangKrok = Win32.SetWindowsHookEx(Win32.WH_KEYBOARD_LL, tangProc, mod, 0);
            musKrok = Win32.SetWindowsHookEx(Win32.WH_MOUSE_LL, musProc, mod, 0);
            if (tangKrok == IntPtr.Zero || musKrok == IntPtr.Zero)
            {
                int fel = Marshal.GetLastWin32Error(); Stoppa();
                throw new InvalidOperationException(Sprak.S("Kunde inte starta inspelningen (fel ", "Could not start recording (error ") + fel + ").");
            }
        }

        // Stoppar och lämnar tillbaka stegen. Tangenter som fortfarande är nere (t.ex. kortkommandot som stoppade) tas bort i slutet.
        public List<Steg> Stoppa()
        {
            if (tangKrok != IntPtr.Zero) Win32.UnhookWindowsHookEx(tangKrok);
            if (musKrok != IntPtr.Zero) Win32.UnhookWindowsHookEx(musKrok);
            tangKrok = musKrok = IntPtr.Zero;
            var ut = new List<Steg>(steg);
            while (ut.Count > 0)
            {
                var s = ut[ut.Count - 1];
                bool kvarNere = s.Typ == StegTyp.Tangent && !s.Upp && nere.Contains(s.Vk);
                bool sistaFlytt = s.Typ == StegTyp.Flytta;
                if (kvarNere || sistaFlytt) ut.RemoveAt(ut.Count - 1); else break;
            }
            // Tangenter som trycktes ned men aldrig släpptes under inspelningen tas också bort – men bara det sista trycket.
            // Tidigare tryck på samma tangent (t.ex. Ctrl i ett Ctrl+C) släpptes och ska vara kvar.
            foreach (var vk in nere)
            {
                int i = ut.FindLastIndex(s => s.Typ == StegTyp.Tangent && s.Vk == vk);
                if (i >= 0 && !ut[i].Upp) ut.RemoveAt(i);
            }
            if (ut.Count > 0) ut[0].Fordrojning = Math.Min(ut[0].Fordrojning, 300);
            steg.Clear();
            return ut;
        }

        int Tid()
        {
            int nu = Environment.TickCount; int d = nu - senast; senast = nu;
            return Math.Max(0, d);
        }

        void Lagg(Steg s) { steg.Add(s); var a = Andrat; if (a != null) a(); }

        IntPtr TangentKrok(int nCode, IntPtr wParam, IntPtr lParam)
        {
            if (nCode >= 0)
            {
                try
                {
                    var k = (Win32.KBDLLHOOKSTRUCT)Marshal.PtrToStructure(lParam, typeof(Win32.KBDLLHOOKSTRUCT));
                    int msg = wParam.ToInt32(); int vk = (int)k.vkCode;
                    bool egen = k.dwExtraInfo == Win32.EgenSignatur;
                    bool ned = msg == Win32.WM_KEYDOWN || msg == Win32.WM_SYSKEYDOWN;
                    bool upp = msg == Win32.WM_KEYUP || msg == Win32.WM_SYSKEYUP;
                    if (!egen && !Fryst && (ned || upp))
                    {
                        if (upp && nereVidStart.Contains(vk)) nereVidStart.Remove(vk);
                        else if (ned && nere.Contains(vk)) { /* automatisk upprepning: hoppa över, tiden fortsätter räknas */ }
                        else
                        {
                            if (ned) nere.Add(vk); else nere.Remove(vk);
                            Lagg(new Steg { Typ = StegTyp.Tangent, Vk = vk, Scan = (int)k.scanCode, Utokad = (k.flags & Win32.LLKHF_EXTENDED) != 0, Upp = upp, Fordrojning = Tid() });
                        }
                    }
                }
                catch { }
            }
            return Win32.CallNextHookEx(tangKrok, nCode, wParam, lParam);
        }

        IntPtr MusKrok(int nCode, IntPtr wParam, IntPtr lParam)
        {
            if (nCode >= 0)
            {
                try
                {
                    var m = (Win32.MSLLHOOKSTRUCT)Marshal.PtrToStructure(lParam, typeof(Win32.MSLLHOOKSTRUCT));
                    if (m.dwExtraInfo != Win32.EgenSignatur && !Fryst) Mus(wParam.ToInt32(), m);
                }
                catch { }
            }
            return Win32.CallNextHookEx(musKrok, nCode, wParam, lParam);
        }

        void Mus(int msg, Win32.MSLLHOOKSTRUCT m)
        {
            int x = m.pt.X, y = m.pt.Y;
            var rot = Win32.RotUnder(x, y);
            // Klick i det här programmets egna fönster spelas inte in.
            if (msg != Win32.WM_MOUSEMOVE && rot != IntPtr.Zero && Win32.ProcessId(rot) == egenPid) return;

            var s = new Steg { X = x, Y = y };
            switch (msg)
            {
                case Win32.WM_MOUSEMOVE:
                    if (!MedMusrorelser) return;
                    if (x == fx && y == fy) return;
                    if (Environment.TickCount - senastFlytt < MinstaFlyttMs) return;
                    senastFlytt = Environment.TickCount; fx = x; fy = y;
                    s.Typ = StegTyp.Flytta; break;
                case Win32.WM_LBUTTONDOWN: s.Typ = StegTyp.Musknapp; s.Knapp = Knapp.Vanster; break;
                case Win32.WM_LBUTTONUP: s.Typ = StegTyp.Musknapp; s.Knapp = Knapp.Vanster; s.Upp = true; break;
                case Win32.WM_RBUTTONDOWN: s.Typ = StegTyp.Musknapp; s.Knapp = Knapp.Hoger; break;
                case Win32.WM_RBUTTONUP: s.Typ = StegTyp.Musknapp; s.Knapp = Knapp.Hoger; s.Upp = true; break;
                case Win32.WM_MBUTTONDOWN: s.Typ = StegTyp.Musknapp; s.Knapp = Knapp.Mitten; break;
                case Win32.WM_MBUTTONUP: s.Typ = StegTyp.Musknapp; s.Knapp = Knapp.Mitten; s.Upp = true; break;
                case Win32.WM_XBUTTONDOWN: case Win32.WM_XBUTTONUP:
                    s.Typ = StegTyp.Musknapp; s.Knapp = (m.mouseData >> 16) == 1 ? Knapp.X1 : Knapp.X2; s.Upp = msg == Win32.WM_XBUTTONUP; break;
                case Win32.WM_MOUSEWHEEL: case Win32.WM_MOUSEHWHEEL:
                    s.Typ = StegTyp.Hjul; s.Hjul = (short)(m.mouseData >> 16); s.Horisontell = msg == Win32.WM_MOUSEHWHEEL; break;
                default: return;
            }
            if (s.Typ != StegTyp.Flytta) { fx = x; fy = y; }
            if (rot != IntPtr.Zero)
            {
                Win32.RECT r;
                if (Win32.GetWindowRect(rot, out r))
                {
                    var info = Info(rot);
                    s.HarFonster = true; s.FProcess = info[0]; s.FKlass = info[1]; s.FTitel = info[2];
                    s.RelX = x - r.Left; s.RelY = y - r.Top;
                }
            }
            s.Fordrojning = Tid();
            Lagg(s);
        }

        // Processnamn, klass och titel per fönster, sparade en sekund (krokar måste vara snabba).
        readonly Dictionary<IntPtr, string[]> infoCache = new Dictionary<IntPtr, string[]>();
        readonly Dictionary<IntPtr, int> infoTid = new Dictionary<IntPtr, int>();
        string[] Info(IntPtr h)
        {
            string[] v; int t;
            if (infoCache.TryGetValue(h, out v) && infoTid.TryGetValue(h, out t) && Environment.TickCount - t < 1000) return v;
            v = new[] { Win32.ProcessNamn(h), Win32.Klass(h), Win32.Titel(h) };
            infoCache[h] = v; infoTid[h] = Environment.TickCount;
            return v;
        }

        public void Dispose() { if (Spelar) Stoppa(); }
    }
}
