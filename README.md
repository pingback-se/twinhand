# Twinhand

**Spela in mus och tangentbord – och låt datorn göra samma sak igen.** Gratis och öppen källkod för Windows, från [pingback](https://pingback.se/tools/).

![Twinhand](docs/skarmbild.png)

## Vad den gör

- **Spela in** klick, tangenttryck, musrörelser och rullhjul med ett kortkommando.
- **Spela upp** en gång, flera gånger eller tills du stoppar, i 0,25–10 gångers hastighet.
- **Letar efter en bild på skärmen.** *Hitta bild* väntar tills till exempel en knapp syns och kan klicka på den. *Om bild finns* kör olika steg beroende på om bilden syns eller inte (OM / ANNARS / SLUT OM). Bilden sparas i makrofilen, så klipp inte ut något hemligt.
- **Känner av en färg.** *Vänta på färg* går vidare när en punkt på skärmen får rätt färg, till exempel när en lampa blir grön. *Om färg* kör olika steg beroende på färgen.
- **Kör andra makron.** Dela upp arbetet i flera makrofiler och kör dem från ett. Ligger filerna i samma mapp hittas de även om mappen flyttas.
- **Upprepar en del.** Markera steg och välj *+ Mer → Upprepa markerade steg*, så körs just de stegen flera gånger.
- **Styr fönster.** Vänta tills ett fönster finns eller är borta, lägg det längst fram, flytta, minimera, maximera eller stäng det. Fönstret väljs med titel, program eller båda.
- **Öppnar program, filer, mappar och webbsidor.**
- **Använder urklipp.** Klistra in en färdig text, skriv ut det som är kopierat, töm urklipp eller vänta tills en kopiering är klar. Det som låg i urklipp byts ut.
- **Slumpade pauser** som blir olika långa varje gång, mellan två tider du väljer.
- **Spela en del av makrot** med pilen bredvid *Spela upp*: ett visst antal gånger, markerade steg, från eller till markören, ett steg i taget, eller allt och sedan fortsätta spela in.
- **Rör musen så pausar den.** Du får tillbaka kontrollen direkt. Fortsätt med Ctrl+Skift+Alt+P eller stoppa med Ctrl+Q.
- **Ruta uppe till vänster** visar hela tiden att det spelas in eller upp, vilket steg det är på och hur du stoppar. Den släpper igenom klick och går att stänga av med *Visa ruta*.
- **Klick som följer fönstret.** Varje klick sparar vilket fönster det gjordes i. Har fönstret flyttats hamnar klicket ändå på rätt ställe.
- **Redigera stegen:** ändra väntetider, ta bort, flytta, lägg till text, paus eller tangentkombination (t.ex. Ctrl+C). Dubbelklicka på ett steg för att ändra det.
- **Spara och öppna** makron som vanliga textfiler (`.twinhand`), som går att läsa och ändra för hand. Omvänt snedstreck skrivs dubbelt i filen (`C:\\Mapp\\fil.xlsx`).
- Allt som hålls nere när uppspelningen slutar släpps – Ctrl eller musknappen fastnar inte.

## Kortkommandon

| Tangenter | Gör |
|---|---|
| Ctrl+Skift+Alt+R | Börja spela in / sluta spela in |
| Ctrl+Skift+Alt+P | Spela upp / fortsätt efter paus |
| Ctrl+Q | Stoppa inspelningen eller uppspelningen (gäller bara medan Twinhand spelar in, spelar upp eller är pausat) |
| Ctrl+Skift+Alt+S | Stoppa uppspelningen eller inspelningen |
| Ctrl+Skift+F5 | Spela ett visst antal gånger (i Twinhands fönster) |
| Ctrl+F5 / Skift+F5 | Spela markerade steg / från markören till slutet |
| Ctrl+Alt+F10 | Spela steget vid markören och gå till nästa |
| Ctrl+S / Ctrl+Skift+S / Ctrl+O | Spara / Spara som / Öppna |

Kortkommandona spelas inte in i makrot. Behöver makrot självt trycka Ctrl+Q lägger du till det med *+ Tangent*.

## Ladda ner

Hämta `Twinhand.exe` under [Releases](https://github.com/pingback-se/twinhand/releases/latest) och dubbelklicka. Ingen installation och inga administratörsrättigheter.

> Filen är ännu inte kodsignerad. Windows SmartScreen visar därför "Windows skyddade datorn". Är du osäker: kör inte programmet, utan vänta på en signerad version. Med **Smart App Control** påslaget går osignerade program inte att starta alls. Se [Code signing policy](CODE_SIGNING.md).

## Bra att veta

- Program som körs som administratör tar inte emot klick och tangenter från ett vanligt program (så fungerar Windows). Starta då Twinhand som administratör också.
- Vissa spel läser tangentbordet på ett sätt som inte påverkas av inspelade tangenttryck.
- Använd det till dina egna program och sidor. Många spel och tjänster förbjuder automatisering i sina villkor.
- Ett makro kan öppna program och skriva på tangentbordet. Öppna bara makrofiler från någon du litar på.
- Windows låter inte alltid ett program ta fokus. Går det inte att lägga fram ett fönster stoppas makrot, om du inte valt *Fortsätt ändå*.

## Bygga själv

```powershell
powershell -ExecutionPolicy Bypass -File build.ps1
```

Använder C#-kompilatorn som följer med Windows (.NET Framework 4.8) – inget att installera. Självtest: `dist\Twinhand.exe --prov resultat.txt`.

## Integritet

Twinhand skickar ingenting över nätet. Inspelningar sparas bara där du själv sparar dem. Valet *Visa ruta* sparas i `%APPDATA%\pingback\Twinhand`. Ingen telemetri, ingen statistik, inga uppdateringskontroller.

## In English

Twinhand records mouse and keyboard input and plays it back – once, many times or until stopped, at 0.25–10× speed. Clicks follow their window if it has moved. Find images and colours on the screen, run other macros, repeat parts of a macro, wait for and control windows, open programs and files, use the clipboard, add random pauses. Edit steps, add text/pauses/key combos, save macros as plain text. Moving the mouse pauses playback, Ctrl+Q stops recording and playback. Hotkeys Ctrl+Shift+Alt+R/P/S. Free, MIT licensed, no network access.

## Vilka gör Twinhand?

[pingback](https://pingback.se) bygger system, appar och hemsidor åt företag. Gör du samma sak om och om igen på jobbet kan det gå att bygga bort helt – [hör av dig](https://pingback.se).

## Licens

MIT © 2026 pingback