using System;
using System.Runtime.InteropServices;

namespace Twinhand
{
    // Ctrl+Q stoppar både inspelning och uppspelning. Trycket sväljs, så det hamnar varken i makrot eller i programmet i förgrunden.
    // Lyssnar på användarens egen mus och eget tangentbord medan ett makro spelas upp.
    // Rör användaren musen pausas uppspelningen, Ctrl+Q stoppar den. Makrots egna händelser räknas inte
    // (de är märkta med EgenSignatur), så ett makro som själv trycker Ctrl+Q stoppar inte sig självt.
    // Krokarna måste installeras från en tråd med meddelandeloop (gränssnittstråden).
    public class Vakt : IDisposable
    {
        const int StillaMs = 400;    // musen ska ha legat stilla så här länge innan en rörelse räknas (handen är ofta kvar efter klicket på Spela upp)
        const int FonsterMs = 500;   // rörelser längre isär än så räknas inte ihop
        const int MinstaPixlar = 15; // en knuff på bordet ska inte pausa

        readonly Uppspelare uppspelare;
        readonly Win32.KrokProc tangProc, musProc; // hålls kvar så att skräpsamlaren inte tar dem
        IntPtr tangKrok = IntPtr.Zero, musKrok = IntPtr.Zero;
        int senastMus; bool armerad; int langd, antal;
        bool ctrlV, ctrlH, qSvald, avslutar;
        readonly System.Windows.Forms.Timer efter = new System.Windows.Forms.Timer { Interval = 800 };

        public event Action MusRord;
        public event Action StoppTryckt;

        public Vakt(Uppspelare u) { uppspelare = u; tangProc = TangentKrok; musProc = MusKrok; efter.Tick += delegate { Stoppa(); }; }

        public void Starta(bool medMus = true)
        {
            Stoppa();
            qSvald = avslutar = false;
            ctrlV = (Win32.GetAsyncKeyState(0xA2) & 0x8000) != 0; ctrlH = (Win32.GetAsyncKeyState(0xA3) & 0x8000) != 0;
            Nollstall();
            var mod = Win32.GetModuleHandle(null);
            tangKrok = Win32.SetWindowsHookEx(Win32.WH_KEYBOARD_LL, tangProc, mod, 0);
            if (medMus) musKrok = Win32.SetWindowsHookEx(Win32.WH_MOUSE_LL, musProc, mod, 0);
            if (tangKrok == IntPtr.Zero || (medMus && musKrok == IntPtr.Zero))
            {
                int fel = Marshal.GetLastWin32Error(); Stoppa();
                throw new InvalidOperationException(Sprak.S("Kunde inte lyssna efter Ctrl+Q och musen (fel ", "Could not listen for Ctrl+Q and the mouse (error ") + fel + ").");
            }
        }

        // Börja om: musen måste ligga stilla en stund igen innan den kan pausa.
        public void Nollstall() { senastMus = Environment.TickCount; armerad = false; langd = antal = 0; }

        // Stoppar, men sväljer Ctrl+Q en liten stund till. Annars kan ett extra tryck avsluta programmet i förgrunden.
        public void StoppaSnart() { if (tangKrok == IntPtr.Zero) return; avslutar = true; efter.Stop(); efter.Start(); }

        public void Stoppa()
        {
            efter.Stop();
            if (tangKrok != IntPtr.Zero) Win32.UnhookWindowsHookEx(tangKrok);
            if (musKrok != IntPtr.Zero) Win32.UnhookWindowsHookEx(musKrok);
            tangKrok = musKrok = IntPtr.Zero;
        }

        IntPtr MusKrok(int nCode, IntPtr wParam, IntPtr lParam)
        {
            if (nCode >= 0)
            {
                try
                {
                    var m = (Win32.MSLLHOOKSTRUCT)Marshal.PtrToStructure(lParam, typeof(Win32.MSLLHOOKSTRUCT));
                    // SetCursorPos kan ge en omärkt rörelse till exakt den plats makrot valde – den är inte användarens.
                    bool egen = m.dwExtraInfo == Win32.EgenSignatur
                        || (wParam.ToInt32() == Win32.WM_MOUSEMOVE && uppspelare.ArEgenPlats(m.pt.X, m.pt.Y));
                    if (!egen) Rorelse(wParam.ToInt32() == Win32.WM_MOUSEMOVE, m.pt);
                }
                catch { }
            }
            return Win32.CallNextHookEx(musKrok, nCode, wParam, lParam);
        }

        void Rorelse(bool flytt, Win32.POINT p)
        {
            int nu = Environment.TickCount, sedan = nu - senastMus; senastMus = nu;
            if (sedan >= StillaMs) armerad = true;
            if (sedan > FonsterMs) langd = antal = 0;
            if (!armerad || avslutar || uppspelare.Pausad) return;
            if (flytt)
            {
                Win32.POINT fore;
                if (!Win32.GetCursorPos(out fore)) return;
                // Taket gör att makrots eget hopp mitt i en liten knuff inte ser ut som en stor rörelse.
                langd += Math.Min(Math.Max(Math.Abs(p.X - fore.X), Math.Abs(p.Y - fore.Y)), 10); antal++;
                if (langd < MinstaPixlar || antal < 2) return;
            }
            langd = antal = 0;
            var a = MusRord; if (a != null) a();
        }

        IntPtr TangentKrok(int nCode, IntPtr wParam, IntPtr lParam)
        {
            if (nCode >= 0)
            {
                try
                {
                    var k = (Win32.KBDLLHOOKSTRUCT)Marshal.PtrToStructure(lParam, typeof(Win32.KBDLLHOOKSTRUCT));
                    if (k.dwExtraInfo != Win32.EgenSignatur)
                    {
                        int msg = wParam.ToInt32();
                        bool ned = msg == Win32.WM_KEYDOWN || msg == Win32.WM_SYSKEYDOWN;
                        if (k.vkCode == 0xA2 || k.vkCode == 0x11) ctrlV = ned;
                        else if (k.vkCode == 0xA3) ctrlH = ned;
                        else if (k.vkCode == 0x51)
                        {
                            // Trycket sväljs, annars skulle programmet i förgrunden också få Ctrl+Q (som ofta betyder avsluta).
                            if (ned && (ctrlV || ctrlH))
                            {
                                if (!qSvald) { qSvald = true; var a = StoppTryckt; if (a != null && !avslutar) a(); }
                                return new IntPtr(1);
                            }
                            if (!ned && qSvald) { qSvald = false; return new IntPtr(1); }
                        }
                    }
                }
                catch { }
            }
            return Win32.CallNextHookEx(tangKrok, nCode, wParam, lParam);
        }

        public void Dispose() { Stoppa(); efter.Dispose(); }
    }
}
