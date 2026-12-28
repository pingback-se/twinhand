# Ändringar

## 1.7.1 – 2026-12-28

- Raden längst ner i fönstret berättar vad pingback gör och länkar till pingback.se.

## 1.7.0 – 2026-12-28

- Vänta på färg och Om färg (under "+ Bild/färg"): makrot känner av färgen på en punkt på skärmen. Punkten väljs med ett förstoringsglas och följer fönstret om det flyttas. Tillåten färgskillnad, väntetid, INTE och ANNARS fungerar som för bilder.
- Kör ett annat makro (under "+ Mer"), ett valt antal gånger. Alla makrofiler läses in och kontrolleras innan något spelas, och ett makro som skulle köra sig självt stoppas.
- Makron med de nya stegen går inte att öppna i 1.6.0 och äldre.

## 1.6.0 – 2026-12-28

- Urklipp (under "+ Mer"): lägg en text i urklipp, klistra in en text, skriv det som ligger i urklipp, töm urklipp, eller vänta tills det finns text där.
- Slumpad paus: "+ Paus" kan vänta olika länge varje gång, mellan två tider du väljer.
- Makron med urklippssteg går inte att öppna i 1.5.0 och äldre. En slumpad paus blir där en vanlig paus med den kortaste tiden.

## 1.5.0 – 2026-12-28

- Upprepa markerade steg: lägger UPPREPA och SLUT UPPREPA runt en del av makrot. Går att lägga inuti varandra och ihop med OM.
- Fönster: vänta tills ett fönster finns eller är borta, lägg det längst fram, flytta eller ändra storlek, minimera, maximera och stäng. Fönstret väljs med titel, program eller båda. Går det inte stoppas makrot, eller fortsätter om man valt det.
- Öppna program, fil, mapp eller webbsida, med eventuella tillägg till programmet.
- Alla tre finns under "+ Mer". Fönstret är lite bredare för att få plats med knappen.
- Rättat: mycket snabba makron kunde göra att fönstret svarade långsamt.
- Makron med de nya stegen går inte att öppna i 1.4.0 och äldre.

## 1.4.0 – 2026-12-28

- Hitta bild på skärmen: väntar tills bilden syns och kan flytta musen dit, klicka, dubbelklicka eller högerklicka. Hittas den inte stoppas makrot, eller fortsätter om man valt det.
- Om bild finns, med ANNARS och SLUT OM. Går att vända (INTE) och att lägga inuti varandra.
- För båda: tillåten färgskillnad, längsta väntetid, hela skärmen eller en del, och en knapp som provar direkt.
- Makron med bildsteg går inte att öppna i 1.3.0 och äldre.

## 1.3.0 – 2026-12-28

- Meny bredvid Spela upp: spela ett visst antal gånger, markerade steg, från markören till slutet, från början till markören, steget vid markören och gå till nästa, eller allt och fortsätt sedan spela in.
- Steg för steg håller ihop tryck och släpp, så att Ctrl+C spelas som en enhet.
- Uppspelningen väntar tills du har släppt kortkommandot som startade den.

## 1.2.0 – 2026-12-28

- Ruta uppe till vänster som syns under inspelning, uppspelning och paus, med tid eller steg och kortkommandon. Den släpper igenom klick. Stängs av med "Visa ruta" i fönstret eller i menyn vid klockan, och valet sparas.
- Under inspelning och uppspelning döljs fönstret helt, även knappen i aktivitetsfältet. Ikonen vid klockan finns kvar.
- När en inspelning avslutas öppnas fönstret längst fram.

## 1.1.1 – 2026-12-28

- Ctrl+Q stoppar även inspelningen, inte bara uppspelningen. Trycket hamnar inte i makrot.
- Rättat: stoppades inspelningen med ett kortkommando försvann Ctrl, Skift eller Alt ur tidigare kombinationer i samma inspelning, så att till exempel Ctrl+C blev ett vanligt C.
- Extra tryck på Ctrl+Q direkt efter stoppet når inte programmet i förgrunden.

## 1.1.0 – 2026-12-28

- Uppspelningen pausar när du rör musen, klickar eller rullar. Ctrl+Skift+Alt+P (eller knappen Fortsätt) spelar vidare där den slutade. En liten knuff på musen räknas inte.
- Ctrl+Q stoppar uppspelningen. Gäller bara medan ett makro spelas eller är pausat, annars fungerar Ctrl+Q som vanligt i andra program.
- Under paus hålls inga tangenter eller musknappar nere.

## 1.0.0 – 2026-12-13

Första versionen.

- Spela in mus och tangentbord (Ctrl+Skift+Alt+R), spela upp (P) och stoppa (S).
- Upprepa ett visst antal gånger eller tills du stoppar, hastighet 0,25–10×.
- Klick följer fönstret om det har flyttats.
- Redigera steg: väntetider, ta bort, flytta, lägg till text, paus och tangentkombinationer, ta bort alla musrörelser.
- Spara och öppna makron som textfiler (`.twinhand`), dra och släpp.
- Svenska och engelska efter Windows språk.