using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows.Forms;

namespace Twinhand
{
    public static class Program
    {
        [STAThread]
        public static void Main(string[] args)
        {
            try { Win32.SetProcessDpiAwarenessContext(new IntPtr(-4)); } catch { } // Per Monitor v2: samma bildpunkter som krokarna och SetCursorPos
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            if (args.Length >= 2 && args[0] == "--prov") { Environment.Exit(Prov.Kor(args[1])); return; }

            bool ny;
            using (var mutex = new Mutex(true, "pingback." + Sprak.Namn, out ny))
            using (var visa = new EventWaitHandle(false, EventResetMode.AutoReset, "pingback." + Sprak.Namn + ".visa"))
            {
                if (!ny) { visa.Set(); return; }
                var f = new Huvudfonster();
                var fil = args.FirstOrDefault(a => !a.StartsWith("--") && File.Exists(a));
                if (fil != null) f.Load += delegate { f.OppnaFil(fil); };
                var lyssnare = new Thread(() =>
                {
                    while (true)
                    {
                        visa.WaitOne();
                        try { f.BeginInvoke((Action)(() => { f.Show(); if (f.WindowState == FormWindowState.Minimized) f.WindowState = FormWindowState.Normal; f.Activate(); })); } catch { return; }
                    }
                }) { IsBackground = true };
                lyssnare.Start();
                Application.ThreadException += (s, e) => Fel(e.Exception);
                Application.Run(f);
            }
        }

        public static void Fel(Exception e)
        {
            try
            {
                var mapp = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "pingback", Sprak.Namn);
                Directory.CreateDirectory(mapp);
                File.AppendAllText(Path.Combine(mapp, "fel.log"), DateTime.Now.ToString("s") + "  " + e + Environment.NewLine);
            }
            catch { }
            MessageBox.Show(Sprak.S("Något gick fel: ", "Something went wrong: ") + e.Message, Sprak.Namn, MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }

        static Icon ikon;
        public static Icon Ikon()
        {
            if (ikon != null) return ikon;
            var s = typeof(Program).Assembly.GetManifestResourceStream("Twinhand.ikon.ico");
            ikon = s != null ? new Icon(s) : SystemIcons.Application;
            return ikon;
        }
    }
}
