using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace Twinhand
{
    // Självtest:  <program>.exe --prov <resultatfil>
    // 1) sparar och läser ett makro med alla sorters steg, 2) spelar upp klick och text i ett eget provfönster,
    // 3) flyttar fönstret och kontrollerar att klicket följer med, 4) spelar in tangenttryck.
    public static class Prov
    {
        public static int Kor(string utfil)
        {
            var rader = new List<string>(); bool ok = true;
            Action<bool, string> kolla = (v, t) => { lock (rader) rader.Add((v ? "OK   " : "FEL  ") + t); if (!v) ok = false; };

            try { Fil(kolla); } catch (Exception e) { kolla(false, "fil: " + e.Message); }

            var f = new Form { Text = Sprak.Namn + "-provfönster", StartPosition = FormStartPosition.Manual, Location = new Point(160, 160), ClientSize = new Size(420, 200), TopMost = true };
            var tb = new TextBox { Location = new Point(20, 20), Width = 360 };
            var btn = new Button { Location = new Point(20, 70), Size = new Size(160, 50), Text = "Klicka" };
            int klick = 0; btn.Click += delegate { klick++; };
            f.Controls.Add(tb); f.Controls.Add(btn);
            f.Show(); Application.DoEvents();

            var arbete = new Thread(() =>
            {
                try { Uppspelning(f, tb, btn, () => klick, kolla); } catch (Exception e) { kolla(false, "uppspelning: " + e.Message); }
                try { PausOchStopp(f, tb, kolla); } catch (Exception e) { kolla(false, "paus: " + e.Message); }
                try { StoppaInspelning(f, tb, kolla); } catch (Exception e) { kolla(false, "stoppa inspelning: " + e.Message); }
                try { Spelmenyn(f, tb, kolla); } catch (Exception e) { kolla(false, "spelmenyn: " + e.Message); }
                try { Bilder(f, tb, kolla); } catch (Exception e) { kolla(false, "bilder: " + e.Message); }
                try { Slingor(f, tb, kolla); } catch (Exception e) { kolla(false, "slingor: " + e.Message); }
                try { FonsterOchProgram(f, tb, kolla); } catch (Exception e) { kolla(false, "fönster: " + e.Message); }
                try { UrklippOchSlump(f, tb, kolla); } catch (Exception e) { kolla(false, "urklipp: " + e.Message); }
                try { Farger(f, tb, kolla); } catch (Exception e) { kolla(false, "färg: " + e.Message); }
                try { AndraMakron(f, tb, kolla); } catch (Exception e) { kolla(false, "andra makron: " + e.Message); }
                try { Inspelning(f, kolla); } catch (Exception e) { kolla(false, "inspelning: " + e.Message); }
            }) { IsBackground = true };
            arbete.Start();
            var slut = DateTime.UtcNow.AddSeconds(150);
            while (arbete.IsAlive && DateTime.UtcNow < slut) { Application.DoEvents(); Thread.Sleep(5); }
            if (arbete.IsAlive) kolla(false, "självtestet tog för lång tid");
            f.Close();

            rader.Add(ok ? "SELFTEST OK" : "SELFTEST FAILED");
            File.WriteAllLines(utfil, rader.ToArray());
            return ok ? 0 : 1;
        }

        static void Fil(Action<bool, string> kolla)
        {
            var m = new Makrot { Upprepa = 3, Hastighet = 2, FoljFonster = false };
            m.Steg.Add(new Steg { Typ = StegTyp.Tangent, Vk = 0x41, Scan = 0x1E, Upp = false, Fordrojning = 10 });
            m.Steg.Add(new Steg { Typ = StegTyp.Tangent, Vk = 0x25, Scan = 0x4B, Utokad = true, Upp = true, Fordrojning = 20 });
            m.Steg.Add(new Steg { Typ = StegTyp.Musknapp, Knapp = Knapp.Hoger, X = -5, Y = 40, Fordrojning = 30, HarFonster = true, FProcess = "app", FKlass = "Kl\tass", FTitel = "Titel med \\ och\nrad", RelX = 7, RelY = 8 });
            m.Steg.Add(new Steg { Typ = StegTyp.Flytta, X = 1, Y = 2, Fordrojning = 40 });
            m.Steg.Add(new Steg { Typ = StegTyp.Hjul, Hjul = -240, Horisontell = true, X = 3, Y = 4, Fordrojning = 50 });
            m.Steg.Add(new Steg { Typ = StegTyp.Text, Text = "Hej\tåäö\n\\n", Fordrojning = 60 });
            m.Steg.Add(new Steg { Typ = StegTyp.Paus, Fordrojning = 1500 });
            var text = m.TillText();
            var tillbaka = Makrot.FranText(text);
            kolla(tillbaka.TillText() == text && tillbaka.Steg.Count == 7 && tillbaka.Steg[5].Text == "Hej\tåäö\n\\n" && tillbaka.Steg[2].FTitel == "Titel med \\ och\nrad" && tillbaka.Upprepa == 3 && !tillbaka.FoljFonster,
                "spara och läsa makrofil (" + tillbaka.Steg.Count + " steg)");
            var utan = Makrot.FranText(text); utan.TaBortMusrorelser();
            kolla(utan.Steg.Count == 6 && utan.Steg[3].Typ == StegTyp.Hjul && utan.Steg[3].Fordrojning == 90, "ta bort musrörelser behåller väntetiden");
        }

        static Point Mitt(Control c) { return (Point)c.Invoke((Func<Point>)(() => c.PointToScreen(new Point(c.Width / 2, c.Height / 2)))); }

        static Steg Klick(Point p, bool upp, Form f)
        {
            var s = new Steg { Typ = StegTyp.Musknapp, Knapp = Knapp.Vanster, Upp = upp, X = p.X, Y = p.Y, Fordrojning = 60 };
            f.Invoke((Action)(() =>
            {
                Win32.RECT r; Win32.GetWindowRect(f.Handle, out r);
                s.HarFonster = true; s.FProcess = Process.GetCurrentProcess().ProcessName; s.FKlass = Win32.Klass(f.Handle); s.FTitel = f.Text;
                s.RelX = p.X - r.Left; s.RelY = p.Y - r.Top;
            }));
            return s;
        }

        static void Uppspelning(Form f, TextBox tb, Button btn, Func<int> klick, Action<bool, string> kolla)
        {
            Thread.Sleep(400);
            f.Invoke((Action)(() => { f.Activate(); Win32.SetForegroundWindow(f.Handle); }));
            var ptb = Mitt(tb); var pbtn = Mitt(btn);
            var m = new Makrot { Upprepa = 1, Hastighet = 1, FoljFonster = true };
            m.Steg.Add(Klick(ptb, false, f)); m.Steg.Add(Klick(ptb, true, f));
            m.Steg.Add(new Steg { Typ = StegTyp.Text, Text = "Hej åäö 123", Fordrojning = 50 });
            m.Steg.Add(Klick(pbtn, false, f)); m.Steg.Add(Klick(pbtn, true, f));
            m.Steg.Add(Klick(pbtn, false, f)); m.Steg.Add(Klick(pbtn, true, f));
            var u = new Uppspelare();
            kolla(u.KorNu(m), "uppspelningen gick utan fel");
            Thread.Sleep(300);
            var text = (string)tb.Invoke((Func<string>)(() => tb.Text));
            kolla(text == "Hej åäö 123", "text inskriven i textrutan (\"" + text + "\")");
            kolla(klick() == 2, "två klick på knappen (" + klick() + ")");

            // Flytta fönstret åt vänster – det inspelade klicket ska följa med. Den gamla platsen ligger då på en tom yta i samma fönster.
            var gammal = Klick(pbtn, false, f); var gammalUpp = Klick(pbtn, true, f);
            f.Invoke((Action)(() => f.Location = new Point(f.Left - 150, f.Top)));
            Thread.Sleep(300);
            var m2 = new Makrot { FoljFonster = true }; m2.Steg.Add(gammal); m2.Steg.Add(gammalUpp);
            u.KorNu(m2); Thread.Sleep(300);
            kolla(klick() == 3, "klicket följde med när fönstret flyttades (" + klick() + ")");
            var m3 = new Makrot { FoljFonster = false }; m3.Steg.Add(gammal.Kopia()); m3.Steg.Add(gammalUpp.Kopia());
            u.KorNu(m3); Thread.Sleep(300);
            kolla(klick() == 3, "utan \"följ fönstret\" hamnar klicket på den gamla platsen (" + klick() + ")");
        }

        static void RorMusen(int dx, int ganger)
        {
            for (int i = 0; i < ganger; i++)
            {
                var m = new Win32.INPUT { type = Win32.INPUT_MOUSE };
                m.u.mi = new Win32.MOUSEINPUT { dx = dx, dy = 0, dwFlags = 0x0001 }; // omärkt rörelse, som från en riktig mus
                Win32.SendInput(1, new[] { m }, Marshal.SizeOf(typeof(Win32.INPUT)));
                Thread.Sleep(15);
            }
        }

        static bool VantaTills(Func<bool> villkor, int ms)
        {
            var slut = DateTime.UtcNow.AddMilliseconds(ms);
            while (DateTime.UtcNow < slut) { if (villkor()) return true; Thread.Sleep(10); }
            return villkor();
        }

        // Rörd mus pausar, fortsätt spelar klart, Ctrl+Q stoppar – men makrots egna rörelser och eget Ctrl+Q gör ingetdera.
        static void PausOchStopp(Form f, TextBox tb, Action<bool, string> kolla)
        {
            var u = new Uppspelare(); var v = new Vakt(u);
            int pauser = 0, stopp = 0; bool? stoppad = null;
            v.MusRord += delegate { pauser++; u.Pausa(); };
            v.StoppTryckt += delegate { stopp++; u.Stoppa(); };
            u.Klar += (s, e) => stoppad = s;
            Func<string> text = () => (string)tb.Invoke((Func<string>)(() => tb.Text));
            Action tom = () => tb.Invoke((Action)(() => { tb.Clear(); f.Activate(); tb.Focus(); }));
            var p = Mitt(tb);

            // 1) bara makrot: rörelser fram och tillbaka och ett eget Ctrl+Q
            tom();
            var m = new Makrot { Upprepa = 1, FoljFonster = false };
            m.Steg.Add(new Steg { Typ = StegTyp.Flytta, X = p.X, Y = p.Y, Fordrojning = 500 });
            for (int i = 0; i < 30; i++) m.Steg.Add(new Steg { Typ = StegTyp.Flytta, X = p.X + (i % 2 == 0 ? 60 : -60), Y = p.Y, Fordrojning = 20 });
            foreach (var t in new[] { new[] { 0xA2, 0 }, new[] { 0x51, 0 }, new[] { 0x51, 1 }, new[] { 0xA2, 1 } })
                m.Steg.Add(new Steg { Typ = StegTyp.Tangent, Vk = t[0], Scan = (int)Win32.MapVirtualKey((uint)t[0], 0), Upp = t[1] == 1, Fordrojning = 20 });
            m.Steg.Add(new Steg { Typ = StegTyp.Text, Text = "klar", Fordrojning = 20 });
            f.Invoke((Action)(() => v.Starta())); u.Starta(m);
            VantaTills(() => stoppad != null, 8000); Thread.Sleep(200);
            kolla(stoppad == false && pauser == 0 && stopp == 0 && text().EndsWith("klar"), "makrots egna rörelser och Ctrl+Q varken pausar eller stoppar (" + pauser + ", " + stopp + ")");

            // 2) användaren rör musen: paus, inget mer skrivs, sedan fortsätt till slutet
            tom(); stoppad = null; pauser = 0;
            var m2 = new Makrot { Upprepa = 1, FoljFonster = false };
            for (int i = 0; i < 20; i++) m2.Steg.Add(new Steg { Typ = StegTyp.Text, Text = ((char)('a' + i)).ToString(), Fordrojning = 100 });
            f.Invoke((Action)(() => v.Starta())); u.Starta(m2);
            Thread.Sleep(700); RorMusen(1, 3); Thread.Sleep(100);
            kolla(!u.Pausad, "en liten knuff på musen pausar inte");
            RorMusen(12, 6);
            bool pausad = VantaTills(() => u.Pausad, 1000); Thread.Sleep(150);
            var vidPaus = text(); Thread.Sleep(700); var efter = text();
            kolla(pausad && vidPaus == efter && efter.Length > 0 && efter.Length < 20, "rörd mus pausar uppspelningen (" + efter + ")");
            f.Invoke((Action)v.Nollstall); u.Fortsatt();
            VantaTills(() => stoppad != null, 8000); Thread.Sleep(200);
            kolla(stoppad == false && text() == "abcdefghijklmnopqrst", "fortsätt spelar resten utan att hoppa över något (" + text() + ")");

            // 3) användaren trycker Ctrl+Q: stopp
            tom(); stoppad = null; stopp = 0;
            f.Invoke((Action)(() => v.Starta())); u.Starta(m2);
            Thread.Sleep(600); Skicka(0xA2, false); Skicka(0x51, false); Skicka(0x51, true); Skicka(0xA2, true);
            bool slut = VantaTills(() => stoppad != null, 1000);
            kolla(slut && stoppad == true && stopp == 1 && text().Length < 20, "Ctrl+Q stoppar uppspelningen (" + text() + ")");

            // 4) Ctrl+Q stoppar även en pausad uppspelning
            stoppad = null; f.Invoke((Action)(() => v.Starta())); u.Starta(m2);
            Thread.Sleep(300); u.Pausa(); Thread.Sleep(200);
            Skicka(0xA2, false); Skicka(0x51, false); Skicka(0x51, true); Skicka(0xA2, true);
            kolla(VantaTills(() => stoppad == true, 1000), "Ctrl+Q stoppar även under paus");
            f.Invoke((Action)v.Stoppa);
        }

        // Det riktiga huvudfönstret: Ctrl+C och X spelas in, Ctrl+Q stoppar. Ctrl+Q får varken hamna i makrot eller i programmet i förgrunden.
        static void StoppaInspelning(Form f, TextBox tb, Action<bool, string> kolla)
        {
            Huvudfonster h = null; int lackt = 0;
            KeyEventHandler lyssna = (s, e) => { if (e.Control && e.KeyCode == Keys.Q) lackt++; };
            f.Invoke((Action)(() => { f.KeyPreview = true; f.KeyDown += lyssna; h = new Huvudfonster(); h.Show(); h.ProvaVisaRuta(true); h.ProvaVaxlaInspelning(); f.Activate(); tb.Focus(); }));
            Thread.Sleep(400);
            bool spelade = h.SpelarIn;
            Func<bool> fonster = () => (bool)f.Invoke((Func<bool>)(() => h.Visible));
            bool gomdIn = !fonster();
            Func<bool> syns = () => (bool)f.Invoke((Func<bool>)(() => h.RutanNu.Visible));
            bool rutaIn = syns(), horn = false, igenom = false, rattFokus = false;
            f.Invoke((Action)(() =>
            {
                var r = h.RutanNu; var y = Screen.FromControl(r).WorkingArea;
                horn = r.Left - y.Left == 12 && r.Top - y.Top == 12 && r.Width > 80 && r.Height > 40;
                igenom = Win32.RotUnder(r.Left + r.Width / 2, r.Top + r.Height / 2) != r.Handle;
                rattFokus = Win32.GetForegroundWindow() == f.Handle;
            }));
            f.Invoke((Action)(() => h.ProvaVisaRuta(false))); Thread.Sleep(250); bool dold = !syns();
            f.Invoke((Action)(() => h.ProvaVisaRuta(true)));
            Skicka(0xA2, false); Skicka(0x43, false); Skicka(0x43, true); Skicka(0xA2, true); Thread.Sleep(50);
            Skicka(0x58, false); Skicka(0x58, true); Thread.Sleep(50);
            for (int i = 0; i < 3; i++) { Skicka(0xA2, false); Skicka(0x51, false); Skicka(0x51, true); Skicka(0xA2, true); Thread.Sleep(30); }
            bool slut = VantaTills(() => !h.SpelarIn, 1500); Thread.Sleep(200);
            bool bortaEfter = !syns();
            bool forst = (bool)f.Invoke((Func<bool>)(() => h.Visible && h.WindowState == FormWindowState.Normal && Win32.GetForegroundWindow() == h.Handle));
            string vk = null;
            f.Invoke((Action)(() =>
            {
                vk = string.Join(",", h.StegNu.Where(s => s.Typ == StegTyp.Tangent).Select(s => s.Vk.ToString("X") + (s.Upp ? "u" : "d")));
                h.StegNu.Clear(); h.StegNu.Add(new Steg { Typ = StegTyp.Paus, Fordrojning = 700 }); h.ProvaSpela();
            }));
            Thread.Sleep(300); bool rutaUpp = h.SpelarUpp && syns(), gomdUpp = h.SpelarUpp && !fonster();
            VantaTills(() => !h.SpelarUpp, 3000); Thread.Sleep(300); bool bortaEfterSpel = !syns();
            f.Invoke((Action)(() =>
            {
                h.StangUtanFraga(); f.KeyDown -= lyssna; f.Activate(); tb.Focus();
            }));
            kolla(rutaIn && rutaUpp && horn, "rutan syns uppe till vänster vid inspelning och uppspelning (" + rutaIn + ", " + rutaUpp + ", " + horn + ")");
            kolla(bortaEfter && bortaEfterSpel && dold, "rutan försvinner när det är klart och går att dölja (" + bortaEfter + ", " + bortaEfterSpel + ", " + dold + ")");
            kolla(gomdIn && gomdUpp, "fönstret och knappen i aktivitetsfältet är borta vid inspelning och uppspelning (" + gomdIn + ", " + gomdUpp + ")");
            kolla(forst, "fönstret öppnas längst fram när inspelningen avslutas");
            kolla(igenom && rattFokus, "rutan släpper igenom klick och tar inte fokus (" + igenom + ", " + rattFokus + ")");
            kolla(spelade && slut, "Ctrl+Q stoppar inspelningen");
            kolla(vk == "A2d,43d,43u,A2u,58d,58u", "Ctrl+C är helt i inspelningen och Ctrl+Q är inte med (" + vk + ")");
            kolla(lackt == 0, "Ctrl+Q når inte programmet i förgrunden (" + lackt + ")");
            Thread.Sleep(300);
        }

        // Ett mönster med många färger, så att det bara finns på ett ställe på skärmen.
        static Bitmap Monster(int ljusare)
        {
            var b = new Bitmap(60, 40);
            for (int y = 0; y < 40; y++) for (int x = 0; x < 60; x++) b.SetPixel(x, y, Color.FromArgb((x * 37 + y * 11) % 240 + ljusare, (x * 13 + y * 53) % 240 + ljusare, (x * y * 7) % 240 + ljusare));
            return b;
        }

        // Hitta bild och Om bild finns, mot ett riktigt fönster på skärmen.
        static void Bilder(Form f, TextBox tb, Action<bool, string> kolla)
        {
            PictureBox pb = null; int klick = 0; Rectangle r = Rectangle.Empty; Ruta ruta = null; Huvudfonster h = null;
            f.Invoke((Action)(() =>
            {
                pb = new PictureBox { Location = new Point(250, 72), Size = new Size(60, 40), Image = Monster(0) }; pb.Click += delegate { klick++; };
                f.Controls.Add(pb); f.Activate(); Win32.SetForegroundWindow(f.Handle); tb.Focus(); f.Refresh(); r = pb.RectangleToScreen(pb.ClientRectangle);
            }));
            Thread.Sleep(300);
            var del = new Rectangle(r.X + 10, r.Y + 8, 30, 20); var mall = BildMall.FranSkarm(del);
            Action<Action> ui = a => { f.Invoke(a); f.Invoke((Action)(() => f.Refresh())); Thread.Sleep(150); };
            Func<string, Steg> text = t => new Steg { Typ = StegTyp.Text, Text = t };
            Func<bool, Steg> om = inte => new Steg { Typ = StegTyp.OmBild, Bild = mall, Tolerans = 0, Inte = inte };
            Func<Steg> annars = () => new Steg { Typ = StegTyp.Annars }, slut = () => new Steg { Typ = StegTyp.SlutOm };
            var u = new Uppspelare(); string fel = null; u.Klar += (s, e) => fel = e;
            Func<Steg[], string> kor = steg => { f.Invoke((Action)(() => { tb.Clear(); tb.Focus(); })); var m = new Makrot(); m.Steg.AddRange(steg); u.KorNu(m); Thread.Sleep(150); return (string)tb.Invoke((Func<string>)(() => tb.Text)); };

            using (var sk = new Skarm())
            {
                var ur = Stopwatch.StartNew(); var t = sk.Hitta(mall, 0, Rectangle.Empty); ur.Stop();
                var utanfor = sk.Hitta(mall, 0, new Rectangle(r.X, r.Y, 30, 40));
                kolla(t == del && utanfor == null, "bilden hittas på rätt plats, och inte utanför valt område (" + t + ", " + ur.ElapsedMilliseconds + " ms)");
                ui(() => pb.Image = Monster(6));
                kolla(sk.Hitta(mall, 0, Rectangle.Empty) == null && sk.Hitta(mall, 10, Rectangle.Empty) == del, "färgskillnaden styr hur lika bilden måste vara");
                ui(() => pb.Image = Monster(0));
            }

            var ja = kor(new[] { om(false), text("ja"), annars(), text("nej"), slut(), text("!") });
            var nastlad = kor(new[] { om(false), om(true), text("x"), annars(), text("y"), slut(), annars(), text("z"), slut(), text("!") });
            ui(() => pb.Visible = false);
            var nej = kor(new[] { om(false), text("ja"), annars(), text("nej"), slut(), text("!") });
            var inteFinns = kor(new[] { om(true), text("borta"), slut(), om(false), text("x"), slut(), text("!") });
            kolla(ja == "ja!" && nej == "nej!" && inteFinns == "borta!" && nastlad == "y!", "om / annars / slut om, även inuti varandra (" + ja + ", " + nej + ", " + inteFinns + ", " + nastlad + ")");

            var hitta = new Steg { Typ = StegTyp.HittaBild, Bild = mall, Tolerans = 0, VantaMax = 400, BildMus = BildMus.Klicka, Rad = 1 };
            var miss = kor(new[] { hitta, text("x") }); bool stoppade = miss == "" && fel != null;
            hitta.StoppaOmMiss = false; var vidare = kor(new[] { hitta, text("x") });
            kolla(stoppade && vidare == "x" && fel == null, "hittas bilden inte stoppas makrot, eller fortsätter om man valt det");
            var visare = new Thread(() => { Thread.Sleep(700); f.Invoke((Action)(() => pb.Visible = true)); }); visare.Start();
            hitta.VantaMax = 5000; hitta.StoppaOmMiss = true; var vantat = kor(new[] { hitta, text("x") }); visare.Join(); Thread.Sleep(200);
            kolla(vantat == "x" && klick == 1 && fel == null, "väntar in bilden och klickar på den (" + klick + ")");

            var alla = new Makrot(); hitta.Omrade = new Rectangle(-10, 5, 300, 200); alla.Steg.AddRange(new[] { hitta, om(true), annars(), slut() });
            var skrivet = alla.TillText(); var last = Makrot.FranText(skrivet); int felrad; last.Block(out felrad);
            kolla(last.TillText() == skrivet && last.Steg[0].Omrade == hitta.Omrade && last.Steg[0].BildMus == BildMus.Klicka && last.Steg[1].Inte && last.Steg[0].Bild.W == 30 && felrad == -1, "bildsteg sparas och läses");
            last.Steg.RemoveAt(3); last.Block(out felrad); int utanSlut = felrad; last.Steg.RemoveAt(1); last.Block(out felrad);
            kolla(utanSlut == 1 && felrad == 1, "saknat SLUT OM och löst ANNARS upptäcks (" + utanSlut + ", " + felrad + ")");

            // Redigeringen i det riktiga fönstret, och steg för steg genom rätt gren.
            string rader = null, kvar = null;
            f.Invoke((Action)(() =>
            {
                h = new Huvudfonster(); h.Show(); h.ProvaVisaRuta(true); h.StegNu.Add(text("a")); h.StegNu.Add(text("b"));
                h.ProvaInfogaBild(om(true), true, 0); rader = string.Join(",", h.StegNu.Select(s => s.Typ)) + "/" + h.MarkorNu;
                f.Activate(); Win32.SetForegroundWindow(f.Handle); tb.Focus(); h.ProvaSpelMeny(4, 1, 0);
            }));
            VantaTills(() => !h.SpelarUpp, 4000); Thread.Sleep(200);
            int gren = (int)f.Invoke((Func<int>)(() => h.MarkorNu));
            f.Invoke((Action)(() => { h.ProvaTaBort(3); kvar = string.Join(",", h.StegNu.Select(s => s.Typ)); h.StangUtanFraga(); f.Activate(); }));
            kolla(rader == "Text,OmBild,Annars,SlutOm,Text/1" && kvar == "Text,Text", "lägga till och ta bort OM (" + rader + " → " + kvar + ")");
            kolla(gren == 3, "steg för steg går till rätt gren (" + gren + ")");

            // Statusrutan ska inte synas när makrot läser skärmen.
            Rectangle yta = Rectangle.Empty; ui(() => { ruta = new Ruta(); ruta.ValjSkarm(); yta = new Rectangle(Screen.FromPoint(Cursor.Position).WorkingArea.X + 20, Screen.FromPoint(Cursor.Position).WorkingArea.Y + 20, 60, 30); });
            var fore = BildMall.FranSkarm(yta); bool undantag = false;
            ui(() => { undantag = Win32.UndantaFranBild(ruta.Handle, true); ruta.Visa("Prov av rutan", "Prov av rutan", "Prov av rutan", Color.White); }); Thread.Sleep(200);
            bool osynlig = BildMall.FranSkarm(yta).Px.SequenceEqual(fore.Px);
            ui(() => Win32.UndantaFranBild(ruta.Handle, false)); Thread.Sleep(200);
            bool synlig = !BildMall.FranSkarm(yta).Px.SequenceEqual(fore.Px);
            ui(() => { ruta.Dispose(); f.Controls.Remove(pb); tb.Focus(); });
            kolla(undantag && osynlig && synlig, "statusrutan skymmer inte det makrot letar efter (" + undantag + ", " + osynlig + ", " + synlig + ")");
        }

        static Steg Skriv(string t) { return new Steg { Typ = StegTyp.Text, Text = t }; }
        static Steg Ny(StegTyp t) { return new Steg { Typ = t }; }
        static Steg Upp(int n) { return new Steg { Typ = StegTyp.Upprepa, Antal = n }; }

        // Kör stegen och lämnar tillbaka det som skrevs i textrutan. fel = felmeddelandet, null om det gick bra.
        static string KorSteg(Form f, TextBox tb, out string fel, params Steg[] steg)
        {
            f.Invoke((Action)(() => { tb.Clear(); f.Activate(); Win32.SetForegroundWindow(f.Handle); tb.Focus(); }));
            string e = null; var u = new Uppspelare(); u.Klar += (s, x) => e = x;
            var m = new Makrot { FoljFonster = false }; m.Steg.AddRange(steg); for (int i = 0; i < steg.Length; i++) steg[i].Rad = i + 1;
            u.KorNu(m); Thread.Sleep(200); fel = e;
            return (string)tb.Invoke((Func<string>)(() => tb.Text));
        }

        // Upprepa en del, även inuti varandra.
        static void Slingor(Form f, TextBox tb, Action<bool, string> kolla)
        {
            string fel; Steg slut = Ny(StegTyp.SlutUpprepa);
            var nastlad = KorSteg(f, tb, out fel, Upp(2), Skriv("a"), Upp(3), Skriv("b"), slut.Kopia(), slut.Kopia(), Skriv("!"));
            var losa = KorSteg(f, tb, out fel, Skriv("x"), slut.Kopia(), Upp(5), Skriv("y")); // en del av ett makro: lösa ändar spelas en gång
            kolla(nastlad == "abbbabbb!" && losa == "xy", "upprepa en del, även inuti varandra (" + nastlad + ", " + losa + ")");

            var m = new Makrot(); m.Steg.AddRange(new[] { Upp(3), Skriv("a"), Upp(2), Skriv("b"), slut.Kopia(), slut.Kopia(), Skriv("c") });
            m.Steg[1].Fordrojning = 10; m.Steg[3].Fordrojning = 100; m.Steg[6].Fordrojning = 1000; int felrad; int block = m.Block(out felrad).Count;
            kolla(m.TotalTid == 1630 && block == 2 && felrad == -1 && m.Indrag(3) == 2 && m.Indrag(4) == 1 && m.Indrag(6) == 0, "tid, par och indrag för upprepade delar (" + m.TotalTid + ")");
            var kors = new Makrot(); kors.Steg.AddRange(new[] { Ny(StegTyp.OmBild), Upp(2), Ny(StegTyp.SlutOm), slut.Kopia() }); kors.Block(out felrad); int k1 = felrad;
            kors.Steg.RemoveAt(2); kors.Steg.RemoveAt(2); kors.Steg.RemoveAt(0); kors.Block(out felrad);
            kolla(k1 == 2 && felrad == 0, "block som korsar varandra eller saknar slut upptäcks (" + k1 + ", " + felrad + ")");

            string rader = null, nekad = null, kvar = null; int markor = 0; Huvudfonster h = null;
            f.Invoke((Action)(() =>
            {
                h = new Huvudfonster(); h.Show(); foreach (var t in "abcd") h.StegNu.Add(Skriv(t.ToString()));
                h.ProvaUpprepa(1, 2, 4); rader = string.Join(",", h.StegNu.Select(s => s.Typ)); markor = h.MarkorNu;
                h.ProvaUpprepa(0, 2, 2); nekad = string.Join(",", h.StegNu.Select(s => s.Typ)); // a + UPPREPA-raden: skulle korsa
                h.ProvaTaBort(4); kvar = string.Join(",", h.StegNu.Select(s => s.Text)); h.StangUtanFraga(); f.Activate();
            }));
            kolla(rader == "Text,Upprepa,Text,Text,SlutUpprepa,Text" && markor == 4 && nekad == rader && kvar == "a,b,c,d", "upprepa läggs runt markerade steg och tas bort som ett par (" + rader + "/" + markor + " → " + kvar + ")");

            // En lång slinga utan väntetider får inte låsa fönstret, och ska gå att stoppa.
            bool svarar = false, stoppad = false;
            f.Invoke((Action)(() => { h = new Huvudfonster(); h.Show(); h.ProvaVisaRuta(true); h.StegNu.AddRange(new[] { Upp(99999), Upp(99999), Ny(StegTyp.Paus), slut.Kopia(), slut.Kopia() }); h.ProvaSpela(); }));
            Thread.Sleep(1500); var ur = Stopwatch.StartNew(); f.Invoke((Action)(() => svarar = h.SpelarUpp)); long ms = ur.ElapsedMilliseconds;
            Skicka(0xA2, false); Skicka(0x51, false); Skicka(0x51, true); Skicka(0xA2, true); stoppad = VantaTills(() => !h.SpelarUpp, 1500); Thread.Sleep(200);
            f.Invoke((Action)(() => { h.StangUtanFraga(); f.Activate(); }));
            kolla(svarar && ms < 500 && stoppad, "en lång slinga låser inte fönstret och Ctrl+Q stoppar den (" + ms + " ms)");
        }

        // Fönstersteg mot ett eget fönster, och öppna program.
        static void FonsterOchProgram(Form f, TextBox tb, Action<bool, string> kolla)
        {
            string fel, namn = "Provmål " + Guid.NewGuid().ToString("N").Substring(0, 8); Form g = null; bool stangd = false;
            Func<FonsterVal, Steg> steg = v => new Steg { Typ = StegTyp.Fonster, Gor = v, FTitel = namn.ToUpper(), VantaMax = 400 };
            Action oppna = () => f.Invoke((Action)(() => { g = new Form { Text = namn + " – fil.txt", StartPosition = FormStartPosition.Manual, Location = new Point(300, 420), Size = new Size(400, 250) }; g.FormClosed += delegate { stangd = true; }; g.Show(); }));
            Func<Func<bool>, bool> nu = v => VantaTills(() => (bool)f.Invoke(v), 2000);

            var saknas = KorSteg(f, tb, out fel, steg(FonsterVal.Vanta), Skriv("x")); bool stopp = saknas == "" && fel != null && fel.Contains(namn.ToUpper());
            var anda = steg(FonsterVal.Vanta); anda.StoppaOmMiss = false; var vidare = KorSteg(f, tb, out fel, anda, Skriv("x")); bool gick = vidare == "x" && fel == null;
            var borta = KorSteg(f, tb, out fel, steg(FonsterVal.VantaBorta), Skriv("x"));
            kolla(stopp && gick && borta == "x" && fel == null, "saknat fönster stoppar makrot, eller fortsätter om man valt det");

            var tr = new Thread(() => { Thread.Sleep(600); oppna(); }); tr.Start();
            var lang = steg(FonsterVal.Vanta); lang.VantaMax = 5000; var ur = Stopwatch.StartNew(); KorSteg(f, tb, out fel, lang); tr.Join();
            kolla(fel == null && g != null && ur.ElapsedMilliseconds > 500, "väntar in ett fönster som öppnas senare (" + ur.ElapsedMilliseconds + " ms)");
            bool fp = Fonster.Hitta(namn, Process.GetCurrentProcess().ProcessName + ".EXE") != IntPtr.Zero && Fonster.Hitta(namn, "finns-inte") == IntPtr.Zero && Fonster.Hitta("", " ") == IntPtr.Zero;
            KorSteg(f, tb, out fel, steg(FonsterVal.VantaBorta)); kolla(fp && fel != null, "programnamnet stämmer av fönstret, och ett fönster som är kvar räknas inte som borta");

            KorSteg(f, tb, out fel, steg(FonsterVal.Fram)); kolla(fel == null && nu(() => Win32.GetForegroundWindow() == g.Handle), "lägger fönstret längst fram (" + fel + ")");
            var fl = steg(FonsterVal.Flytta); fl.X = 220; fl.Y = 330; fl.Bredd = 460; fl.Hojd = 280; KorSteg(f, tb, out fel, fl); bool flyttad = nu(() => g.Bounds == new Rectangle(220, 330, 460, 280));
            fl.X = 240; fl.Bredd = 0; KorSteg(f, tb, out fel, fl); bool bara = nu(() => g.Bounds == new Rectangle(240, 330, 460, 280));
            kolla(flyttad && bara, "flyttar fönstret, med och utan ny storlek (" + f.Invoke((Func<string>)(() => g.Bounds.ToString())) + ")");
            KorSteg(f, tb, out fel, steg(FonsterVal.Maximera)); bool max = nu(() => g.WindowState == FormWindowState.Maximized);
            KorSteg(f, tb, out fel, steg(FonsterVal.Minimera)); bool min = nu(() => g.WindowState == FormWindowState.Minimized);
            KorSteg(f, tb, out fel, steg(FonsterVal.Fram)); bool upp = nu(() => g.WindowState != FormWindowState.Minimized && Win32.GetForegroundWindow() == g.Handle);
            kolla(max && min && upp, "maximerar, minimerar och tar fram ett minimerat fönster (" + max + ", " + min + ", " + upp + ")");
            KorSteg(f, tb, out fel, steg(FonsterVal.Stang), steg(FonsterVal.VantaBorta)); kolla(fel == null && stangd, "stänger fönstret");

            var fil = Path.Combine(Path.GetTempPath(), namn.Replace(' ', '-') + ".txt");
            KorSteg(f, tb, out fel, new Steg { Typ = StegTyp.Oppna, Text = "%ComSpec%", Argument = "/c echo hej> \"%TEMP%\\" + Path.GetFileName(fil) + "\"" });
            bool oppnade = fel == null && VantaTills(() => File.Exists(fil), 8000); Thread.Sleep(500); try { File.Delete(fil); } catch { }
            string fel2; var efterFel = KorSteg(f, tb, out fel2, new Steg { Typ = StegTyp.Oppna, Text = "finns-inte-" + namn }, Skriv("x"));
            kolla(oppnade && fel2 != null && efterFel == "", "öppnar ett program med tillägg, och stoppar om det inte finns (" + oppnade + ", " + fel2 + ")");

            var m = new Makrot(); fl.FTitel = "a=b\tc"; fl.FProcess = "app"; m.Steg.AddRange(new[] { fl, Upp(7), new Steg { Typ = StegTyp.Oppna, Text = "C:\\ny mapp\\t.txt", Argument = "/a \"b c\"" }, Ny(StegTyp.SlutUpprepa) });
            var skrivet = m.TillText(); var last = Makrot.FranText(skrivet);
            kolla(last.TillText() == skrivet && last.Steg[0].FTitel == "a=b\tc" && last.Steg[0].Gor == FonsterVal.Flytta && last.Steg[0].Hojd == 280 && last.Steg[1].Antal == 7 && last.Steg[2].Text == "C:\\ny mapp\\t.txt" && last.Steg[2].Argument == "/a \"b c\"", "de nya stegen sparas och läses");
            f.Invoke((Action)(() => { f.Activate(); tb.Focus(); })); Thread.Sleep(200);
        }

        // Vänta på färg och Om färg mot en färgad yta i provfönstret, och att välja en punkt med musen.
        static void Farger(Form f, TextBox tb, Action<bool, string> kolla)
        {
            Panel yta = null; Point mitt = Point.Empty; string fel;
            f.Invoke((Action)(() => { yta = new Panel { Location = new Point(250, 72), Size = new Size(60, 40), BackColor = Color.FromArgb(200, 40, 60) }; f.Controls.Add(yta); f.Refresh(); mitt = yta.PointToScreen(new Point(30, 20)); }));
            Action<Color> farga = c => { f.Invoke((Action)(() => { yta.BackColor = c; yta.Refresh(); })); Thread.Sleep(100); };
            Func<StegTyp, bool, Steg> steg = (t, inte) => new Steg { Typ = t, X = mitt.X, Y = mitt.Y, Farg = 0xC8283C, Tolerans = 0, Inte = inte, VantaMax = t == StegTyp.VantaFarg ? 400 : 0 };
            Func<string> gren = () => KorSteg(f, tb, out fel, steg(StegTyp.OmFarg, false), Skriv("röd"), Ny(StegTyp.Annars), Skriv("annan"), Ny(StegTyp.SlutOm), steg(StegTyp.OmFarg, true), Skriv("-inte"), Ny(StegTyp.SlutOm), Skriv("!"));
            Thread.Sleep(150); var ja = gren(); farga(Color.FromArgb(205, 40, 60)); var nej = gren();
            int nu; var u = new Uppspelare(); var tolk = steg(StegTyp.OmFarg, false); tolk.Tolerans = 4; bool fyra = u.FargNu(tolk, false, out nu); tolk.Tolerans = 5; bool fem = u.FargNu(tolk, false, out nu);
            kolla(ja == "röd!" && nej == "annan-inte!" && !fyra && fem && nu == 0xCD283C, "om färg, INTE och tillåten skillnad (" + ja + ", " + nej + ", " + Steg.FargNamn(nu) + ")");

            var miss = KorSteg(f, tb, out fel, steg(StegTyp.VantaFarg, false), Skriv("x")); bool stopp = miss == "" && fel != null && fel.Contains("#CD283C");
            var utanfor = steg(StegTyp.VantaFarg, false); utanfor.X = Skarm.Hela.Right + 500; utanfor.StoppaOmMiss = false; var vidare = KorSteg(f, tb, out fel, utanfor, Skriv("x"));
            var tr = new Thread(() => { Thread.Sleep(700); farga(Color.FromArgb(200, 40, 60)); }); tr.Start();
            var lang = steg(StegTyp.VantaFarg, false); lang.VantaMax = 5000; var ur = Stopwatch.StartNew(); var kom = KorSteg(f, tb, out fel, lang, Skriv("x")); tr.Join();
            kolla(stopp && vidare == "x" && kom == "x" && fel == null && ur.ElapsedMilliseconds > 600, "väntar på färgen, stoppar eller fortsätter om den inte kommer (" + ur.ElapsedMilliseconds + " ms)");

            var foljer = steg(StegTyp.OmFarg, false); f.Invoke((Action)(() => { foljer.KopplaFonster(f.Handle); f.Location = new Point(f.Left + 90, f.Top + 30); f.Refresh(); })); Thread.Sleep(250);
            bool med = u.FargNu(foljer, true, out nu), utan = new Uppspelare().FargNu(foljer, false, out nu);
            kolla(med && !utan, "punkten följer med när fönstret flyttas (" + med + ", " + utan + ")");

            var m = new Makrot(); m.Steg.AddRange(new[] { foljer, Ny(StegTyp.Annars), Upp(2), steg(StegTyp.VantaFarg, true), Ny(StegTyp.SlutUpprepa), Ny(StegTyp.SlutOm) }); var text = m.TillText(); var last = Makrot.FranText(text); int rad;
            kolla(last.TillText() == text && last.Steg[0].Farg == 0xC8283C && last.Steg[0].HarFonster && last.Steg[0].RelX == foljer.RelX && last.Steg[3].Inte && last.BlockFel(out rad) == null && last.Indrag(3) == 2, "färgsteg sparas och läses");

            // Den riktiga skärmväljaren, med ett klick på färgen.
            Point vald = Point.Empty, mal = Mitt(yta); int farg = -1; bool klart = false, svar = false;
            f.BeginInvoke((Action)(() => { svar = ValjPunkt.Valj(out vald, out farg); klart = true; }));
            Thread.Sleep(900); Win32.SetCursorPos(mal.X, mal.Y); Thread.Sleep(150); Win32.Mus(Win32.MOUSEEVENTF_LEFTDOWN, 0); Win32.Mus(Win32.MOUSEEVENTF_LEFTUP, 0); VantaTills(() => klart, 3000);
            if (!klart) { Skicka(0x1B, false); Skicka(0x1B, true); VantaTills(() => klart, 2000); }
            kolla(svar && vald == mal && farg == 0xC8283C, "väljer en punkt på skärmen (" + vald + ", " + Steg.FargNamn(farg) + ")");
            f.Invoke((Action)(() => { f.Controls.Remove(yta); yta.Dispose(); f.Location = new Point(f.Left - 90, f.Top - 30); f.Activate(); tb.Focus(); })); Thread.Sleep(200);
        }

        // Makron som kör andra makron, från filer i en egen tillfällig mapp.
        static void AndraMakron(Form f, TextBox tb, Action<bool, string> kolla)
        {
            var mapp = Path.Combine(Path.GetTempPath(), "twinhand-prov-" + Guid.NewGuid().ToString("N").Substring(0, 8)); Directory.CreateDirectory(mapp);
            try
            {
                Func<string, int, Steg> kor = (n, antal) => new Steg { Typ = StegTyp.KorMakro, Text = Path.Combine(mapp, n), Antal = antal };
                Action<string, Steg[]> spara = (n, steg) => { var x = new Makrot { Upprepa = 0 }; x.Steg.AddRange(steg); x.Spara(Path.Combine(mapp, n)); };
                string fel, felInre, felSaknas, felSjalv, felBlock;
                spara("c.twinhand", new[] { Skriv("c") });
                spara("b å.twinhand", new[] { Skriv("b"), new Steg { Typ = StegTyp.KorMakro, Text = "c.twinhand", Antal = 2 } }); // bara filnamn: samma mapp
                var ut = KorSteg(f, tb, out fel, Skriv("a"), Upp(2), kor("b å.twinhand", 2), Ny(StegTyp.SlutUpprepa), Skriv("!"));
                kolla(ut == "abccbccbccbcc!" && fel == null, "kör andra makron, flera gånger och inuti varandra (" + ut + ")");

                var flyttad = new Makrot { Mapp = mapp, FoljFonster = false }; flyttad.Steg.Add(new Steg { Typ = StegTyp.KorMakro, Text = "C:\\fanns-forut\\c.twinhand", Antal = 1 });
                f.Invoke((Action)(() => { tb.Clear(); f.Activate(); Win32.SetForegroundWindow(f.Handle); tb.Focus(); })); bool gick = new Uppspelare().KorNu(flyttad); Thread.Sleep(200);
                kolla(gick && (string)tb.Invoke((Func<string>)(() => tb.Text)) == "c", "hittar makrot i samma mapp om filerna har flyttats");

                var s1 = KorSteg(f, tb, out felSaknas, Skriv("x"), kor("finns-inte.twinhand", 1));
                spara("x.twinhand", new[] { kor("y.twinhand", 1) }); spara("y.twinhand", new[] { Skriv("y"), kor("x.twinhand", 1) }); var s2 = KorSteg(f, tb, out felSjalv, Skriv("x"), kor("x.twinhand", 1));
                spara("trasig.twinhand", new[] { Upp(2), Skriv("t") }); var s3 = KorSteg(f, tb, out felBlock, Skriv("x"), kor("trasig.twinhand", 1));
                spara("inre.twinhand", new[] { Skriv("i"), new Steg { Typ = StegTyp.Fonster, FTitel = "finns-inte-" + Guid.NewGuid() } }); var s4 = KorSteg(f, tb, out felInre, kor("inre.twinhand", 1), Skriv("x"));
                kolla(s1 + s2 + s3 == "" && felSaknas != null && felSjalv != null && felBlock != null, "saknat makro, makro som kör sig självt och trasigt block stoppas innan något spelas (" + felSjalv + ")");
                kolla(s4 == "i" && felInre != null && felInre.StartsWith("inre: ") && felInre.Contains(" 2:"), "ett fel inuti säger vilket makro och vilken rad (" + felInre + ")");
                var m = new Makrot(); m.Steg.Add(kor("b å.twinhand", 3)); var last = Makrot.FranText(m.TillText()); kolla(last.TillText() == m.TillText() && last.Steg[0].Text == m.Steg[0].Text && last.Steg[0].Antal == 3, "kör makro sparas och läses");
            }
            finally { try { Directory.Delete(mapp, true); } catch { } }
        }

        // Urklippet är användarens: det som låg där läggs tillbaka efteråt.
        static void UrklippOchSlump(Form f, TextBox tb, Action<bool, string> kolla)
        {
            DataObject spar = null;
            f.Invoke((Action)(() => { var d = Clipboard.GetDataObject(); if (d == null) return; foreach (var n in d.GetFormats(false)) { try { var v = d.GetData(n, false); if (v != null) { if (spar == null) spar = new DataObject(); spar.SetData(n, false, v); } } catch { } } }));
            try
            {
                Func<UrklippVal, string, Steg> k = (v, t) => new Steg { Typ = StegTyp.Urklipp, Klipp = v, Text = t, VantaMax = 400 };
                Func<int, int, Steg> tangent = (vk, upp) => new Steg { Typ = StegTyp.Tangent, Vk = vk, Scan = (int)Win32.MapVirtualKey((uint)vk, 0), Upp = upp == 1, Utokad = vk == 0x23 || vk == 0x24, Fordrojning = 20 };
                string fel;
                var klistrat = KorSteg(f, tb, out fel, k(UrklippVal.Klistra, "Åäö €"), k(UrklippVal.Klistra, "-två")); var lag = Urklipp.Hamta();
                kolla(klistrat == "Åäö €-två" && lag == "-två" && fel == null, "klistrar in två texter i följd utan att blanda ihop dem (" + klistrat + ")");
                var skrivet = KorSteg(f, tb, out fel, k(UrklippVal.Satt, "ett\ttvå"), k(UrklippVal.Tom, "")); bool tomt = skrivet == "" && !Urklipp.HarText;
                Urklipp.Satt("a\nb"); bool rad = Urklipp.Hamta() == "a\r\nb";
                skrivet = KorSteg(f, tb, out fel, k(UrklippVal.Satt, "skrivs åäö"), k(UrklippVal.Skriv, ""));
                kolla(tomt && rad && skrivet == "skrivs åäö" && fel == null, "lägger i urklipp, tömmer och skriver ut urklippet (" + tomt + ", " + rad + ", " + skrivet + ")");
                KorSteg(f, tb, out fel, k(UrklippVal.Tom, ""), k(UrklippVal.Vanta, ""), Skriv("x")); bool stopp = fel != null && (string)tb.Invoke((Func<string>)(() => tb.Text)) == "";
                var ut = KorSteg(f, tb, out fel, Skriv("kopia"), k(UrklippVal.Tom, ""), tangent(0x24, 0), tangent(0x24, 1), tangent(0xA0, 0), tangent(0x23, 0), tangent(0x23, 1), tangent(0xA0, 1), tangent(0xA2, 0), tangent(0x43, 0), tangent(0x43, 1), tangent(0xA2, 1), k(UrklippVal.Vanta, ""), tangent(0x23, 0), tangent(0x23, 1), k(UrklippVal.Skriv, ""));
                kolla(stopp && ut == "kopiakopia" && fel == null, "väntar på det som kopieras, och stoppar om inget kommer (" + stopp + ", " + ut + ", " + (fel ?? "inget fel") + ")");

                var s = new Steg { Typ = StegTyp.Paus, Fordrojning = 200, SlumpMax = 600 }; var slump = new Random(1);
                var tider = Enumerable.Range(0, 500).Select(i => s.Vantetid(slump)).ToArray(); var fast = new Steg { Typ = StegTyp.Paus, Fordrojning = 700, SlumpMax = 600 };
                kolla(tider.Min() >= 200 && tider.Min() < 230 && tider.Max() <= 600 && tider.Max() > 570 && fast.Vantetid(slump) == 700, "slumpad paus håller sig mellan kortaste och längsta tiden (" + (int)tider.Min() + "–" + (int)tider.Max() + " ms)");
                var ur = new List<long>(); for (int i = 0; i < 5; i++) { var m = new Makrot(); m.Steg.Add(s); var u = new Uppspelare(); var sw = Stopwatch.StartNew(); u.KorNu(m); ur.Add(sw.ElapsedMilliseconds); }
                kolla(ur.Min() >= 199 && ur.Max() < 800 && ur.Distinct().Count() > 1, "uppspelningen väntar olika länge (" + string.Join(", ", ur) + " ms)");
                var alla = new Makrot(); var kv = k(UrklippVal.Klistra, "a=b\tc\nd"); kv.StoppaOmMiss = false; alla.Steg.AddRange(new[] { s, kv, fast }); var text = alla.TillText(); var last = Makrot.FranText(text);
                kolla(last.TillText() == text && last.Steg[0].SlumpMax == 600 && last.Steg[1].Text == "a=b\tc\nd" && last.Steg[1].Klipp == UrklippVal.Klistra && !last.Steg[1].StoppaOmMiss && last.Steg[2].SlumpMax == 0 && alla.TotalTid == 1100, "urklipp och slumpad paus sparas och läses");
            }
            finally { f.Invoke((Action)(() => { try { if (spar != null) Clipboard.SetDataObject(spar, true, 10, 50); else Clipboard.Clear(); } catch { } f.Activate(); tb.Focus(); })); }
        }

        // Valen i menyn bredvid Spela upp, i det riktiga huvudfönstret. Stegen skriver a–e i textrutan.
        static void Spelmenyn(Form f, TextBox tb, Action<bool, string> kolla)
        {
            Huvudfonster h = null;
            f.Invoke((Action)(() => { h = new Huvudfonster(); h.Show(); h.ProvaVisaRuta(true); for (int i = 0; i < 5; i++) h.StegNu.Add(new Steg { Typ = StegTyp.Text, Text = ((char)('a' + i)).ToString(), Fordrojning = 20 }); }));
            Func<string> text = () => (string)tb.Invoke((Func<string>)(() => tb.Text));
            Func<int, int, int, string> kor = (val, markor, antal) =>
            {
                f.Invoke((Action)(() => { tb.Clear(); f.Activate(); Win32.SetForegroundWindow(f.Handle); tb.Focus(); h.ProvaSpelMeny(val, markor, antal); }));
                f.Invoke((Action)(() => { Win32.SetForegroundWindow(f.Handle); tb.Focus(); }));
                VantaTills(() => !h.SpelarUpp, 4000); Thread.Sleep(200);
                return text();
            };
            var mark = kor(1, 1, 2); var fran = kor(2, 2, 0); var till = kor(3, 2, 0);
            kolla(mark == "bc" && fran == "cde" && till == "abc", "spela markerade, från markören och till markören (" + mark + ", " + fran + ", " + till + ")");

            var steg = kor(4, 1, 0); int efter = (int)f.Invoke((Func<int>)(() => h.MarkorNu));
            var sista = kor(4, 4, 0); int efterSista = (int)f.Invoke((Func<int>)(() => h.MarkorNu));
            kolla(steg == "b" && efter == 2 && sista == "e" && efterSista == 0, "spela steget vid markören och gå till nästa (" + steg + " → " + efter + ", " + sista + " → " + efterSista + ")");

            var m = new Makrot();
            foreach (var t in new[] { new[] { 0xA2, 0 }, new[] { 0x43, 0 }, new[] { 0x43, 1 }, new[] { 0xA2, 1 }, new[] { 0x58, 0 } }) m.Steg.Add(new Steg { Typ = StegTyp.Tangent, Vk = t[0], Upp = t[1] == 1 });
            kolla(m.SlutPaEnhet(0) == 3 && m.SlutPaEnhet(1) == 2 && m.SlutPaEnhet(4) == 4, "steg för steg håller ihop Ctrl+C");

            var allt = kor(5, 0, 0); bool spelarIn = VantaTills(() => h.SpelarIn, 1000);
            f.Invoke((Action)(() => { f.Activate(); Win32.SetForegroundWindow(f.Handle); tb.Focus(); })); Thread.Sleep(200);
            Skicka(0x51, false); Skicka(0x51, true); Thread.Sleep(50);
            Skicka(0xA2, false); Skicka(0x51, false); Skicka(0x51, true); Skicka(0xA2, true);
            VantaTills(() => !h.SpelarIn, 1500); Thread.Sleep(200);
            string slut = null;
            f.Invoke((Action)(() => { slut = string.Join(",", h.StegNu.Where(s => s.Typ != StegTyp.Flytta).Select(s => s.Typ == StegTyp.Text ? s.Text : s.Vk.ToString("X") + (s.Upp ? "u" : "d"))); h.StangUtanFraga(); f.Activate(); tb.Focus(); }));
            kolla(allt == "abcde" && spelarIn && slut == "a,b,c,d,e,51d,51u", "spela allt och fortsätt spela in sist (" + allt + ", " + slut + ")");
            Thread.Sleep(300);
        }

        static void Inspelning(Form f, Action<bool, string> kolla)
        {
            var insp = new Inspelare { MedMusrorelser = false };
            f.Invoke((Action)insp.Starta);
            Thread.Sleep(200);
            Skicka(0x51, false); Thread.Sleep(30); Skicka(0x51, true); Thread.Sleep(30);  // Q
            Skicka(0x10, false); Skicka(0x57, false); Skicka(0x57, true); Skicka(0x10, true); // Skift+W
            Win32.Tangent(0x45, 0x12, false, false); Win32.Tangent(0x45, 0x12, false, true); // E från "oss själva" ska inte spelas in
            Thread.Sleep(300);
            var steg = (List<Steg>)f.Invoke((Func<List<Steg>>)insp.Stoppa);
            var vk = string.Join(",", steg.Select(s => s.Vk.ToString("X") + (s.Upp ? "u" : "d")));
            kolla(vk == "51d,51u,A0d,57d,57u,A0u", "inspelning av tangenttryck (" + vk + ")");
        }

        static void Skicka(ushort vk, bool upp)
        {
            var i = new Win32.INPUT { type = Win32.INPUT_KEYBOARD };
            i.u.ki = new Win32.KEYBDINPUT { wVk = vk, wScan = (ushort)Win32.MapVirtualKey(vk, 0), dwFlags = upp ? Win32.KEYEVENTF_KEYUP : 0 };
            Win32.SendInput(1, new[] { i }, Marshal.SizeOf(typeof(Win32.INPUT)));
        }
    }
}
