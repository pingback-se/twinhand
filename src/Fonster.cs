using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;

namespace Twinhand
{
    // Hittar och styr andra programs fönster. Allt skickas asynkront, så att ett program som hängt sig inte låser makrot.
    public static class Fonster
    {
        [DllImport("user32.dll")] static extern bool ShowWindowAsync(IntPtr h, int cmd);
        [DllImport("user32.dll")] static extern bool IsZoomed(IntPtr h);
        [DllImport("user32.dll")] static extern IntPtr GetLastActivePopup(IntPtr h);
        [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr h, int attribut, out int varde, int storlek);
        const int SW_MAXIMIZE = 3, SW_MINIMIZE = 6, SW_RESTORE = 9, DWMWA_CLOAKED = 14;
        const uint WM_CLOSE = 0x10, SWP_NOZORDER = 4, SWP_ASYNCWINDOWPOS = 0x4000;

        // Fönster som syns för användaren, överst först. Windows har många osynliga ("cloaked") fönster som annars skulle räknas.
        public static List<IntPtr> Synliga()
        {
            var l = new List<IntPtr>();
            Win32.EnumWindows(delegate(IntPtr h, IntPtr x)
            {
                int dolt;
                if (Win32.IsWindowVisible(h) && Win32.Titel(h).Length > 0 && !(DwmGetWindowAttribute(h, DWMWA_CLOAKED, out dolt, 4) == 0 && dolt != 0)) l.Add(h);
                return true;
            }, IntPtr.Zero);
            return l;
        }

        // Titeln ska innehålla texten och programmet heta så. Tomt = vad som helst. Exakt titel går före, annars tas det översta.
        public static IntPtr Hitta(string titel, string program)
        {
            titel = (titel ?? "").Trim(); program = Program(program);
            if (titel.Length == 0 && program.Length == 0) return IntPtr.Zero;
            IntPtr forsta = IntPtr.Zero;
            foreach (var h in Synliga())
            {
                var t = Win32.Titel(h).Trim();
                if (t.IndexOf(titel, StringComparison.OrdinalIgnoreCase) < 0) continue;
                if (program.Length > 0 && !string.Equals(Win32.ProcessNamn(h), program, StringComparison.OrdinalIgnoreCase)) continue;
                if (t.Length == titel.Length) return h;
                if (forsta == IntPtr.Zero) forsta = h;
            }
            return forsta;
        }

        // Översta fönstret under en punkt, utom de som hör till processen utom.
        public static IntPtr Under(int x, int y, uint utom)
        {
            foreach (var h in Synliga())
            {
                Win32.RECT r;
                if (!Win32.IsIconic(h) && Win32.ProcessId(h) != utom && Win32.GetWindowRect(h, out r) && x >= r.Left && x < r.Right && y >= r.Top && y < r.Bottom) return h;
            }
            return IntPtr.Zero;
        }

        // "Notepad.exe" och "notepad" är samma program.
        public static string Program(string p) { p = (p ?? "").Trim(); return p.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? p.Substring(0, p.Length - 4) : p; }

        public static bool ArForst(IntPtr h) { var f = Win32.GetForegroundWindow(); return f == h || f == GetLastActivePopup(h); }

        // Ett försök. Det kan dröja innan fönstret kommit fram, så den som anropar kollar ArForst och försöker igen.
        public static void LaggForst(IntPtr h)
        {
            if (Win32.IsIconic(h)) ShowWindowAsync(h, SW_RESTORE);
            // Windows ger bara fokus åt den som skickade den senaste inmatningen. En tom mushändelse räcker.
            Win32.Mus(0, 0);
            Win32.SetForegroundWindow(GetLastActivePopup(h));
        }

        public static void Flytta(IntPtr h, int x, int y, int bredd, int hojd)
        {
            if (Win32.IsIconic(h) || IsZoomed(h))
            {
                ShowWindowAsync(h, SW_RESTORE);
                for (int i = 0; i < 50 && (Win32.IsIconic(h) || IsZoomed(h)); i++) Thread.Sleep(10);
            }
            bool storlek = bredd > 0 && hojd > 0;
            Win32.SetWindowPos(h, IntPtr.Zero, x, y, bredd, hojd, SWP_NOZORDER | Win32.SWP_NOACTIVATE | SWP_ASYNCWINDOWPOS | (storlek ? 0 : Win32.SWP_NOSIZE));
        }

        public static void Minimera(IntPtr h) { ShowWindowAsync(h, SW_MINIMIZE); }
        public static void Maximera(IntPtr h) { ShowWindowAsync(h, SW_MAXIMIZE); }
        public static void Stang(IntPtr h) { Win32.PostMessage(h, WM_CLOSE, IntPtr.Zero, IntPtr.Zero); } // som krysset: programmet får fråga om man vill spara
    }
}
