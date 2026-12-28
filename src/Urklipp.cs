using System;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace Twinhand
{
    // Text i Windows urklipp. Urklippet kräver en STA-tråd och kan vara låst av ett annat program en kort stund, därför en egen tråd och nya försök.
    public static class Urklipp
    {
        [DllImport("user32.dll")] static extern bool IsClipboardFormatAvailable(uint format);

        public static bool HarText { get { return IsClipboardFormatAvailable(13); } } // CF_UNICODETEXT. Öppnar inte urklippet, så det stör ingen.

        public static string Hamta() { return Kor(() => Clipboard.GetText()); }
        public static void Tom() { Kor(() => { Clipboard.Clear(); return ""; }); }
        public static void Satt(string text)
        {
            text = (text ?? "").Replace("\r", "").Replace("\n", "\r\n");
            if (text.Length == 0) Tom(); else Kor(() => { Clipboard.SetDataObject(text, true); return ""; });
        }

        static string Kor(Func<string> gor)
        {
            string svar = null; Exception fel = null;
            var t = new Thread(() =>
            {
                for (int i = 0; i < 20; i++)
                {
                    try { svar = gor(); fel = null; return; }
                    catch (ExternalException e) { fel = e; Thread.Sleep(50); }
                    catch (Exception e) { fel = e; return; }
                }
            }) { IsBackground = true, Name = "Urklipp" };
            t.SetApartmentState(ApartmentState.STA); t.Start();
            // Programmet som äger urklippet kan ha hängt sig. Makrot får inte hänga sig med det.
            if (!t.Join(5000) || fel != null) throw new InvalidOperationException(Sprak.S("Urklippet används av ett annat program och gick inte att läsa eller ändra.", "The clipboard is in use by another program and could not be read or changed."));
            return svar;
        }
    }
}
