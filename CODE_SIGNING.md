# Code signing policy

Free code signing provided by [SignPath.io](https://about.signpath.io), certificate by [SignPath Foundation](https://signpath.org).
*(Gäller när ansökan hos SignPath Foundation är godkänd. Tills dess släpps osignerade byggen, tydligt märkta som osignerade.)*

## Hur en release blir till

1. All källkod finns i det här förrådet. Inget binärt läggs in för hand.
2. GitHub Actions (`.github/workflows/build.yml`) bygger `Twinhand.exe` från en tagg (`v*`) med `build.ps1` och kör självtestet.
3. Bygget skickas till SignPath för signering. En godkännare måste godkänna varje signering manuellt.
4. Den signerade filen och dess SHA-256 läggs upp som GitHub-release. Tills signeringen är godkänd släpps osignerade byggen på samma sätt, tydligt märkta som osignerade.

## Roller

| Roll | Vem |
|---|---|
| Författare (committers) | pingback – [@Squid84](https://github.com/Squid84), medlem i organisationen [pingback-se](https://github.com/pingback-se) |
| Granskare (reviewers) | pingback – @Squid84 |
| Godkännare (approvers) | pingback – @Squid84 |

Bidrag från andra granskas innan de slås ihop.

## Integritet / Privacy

Twinhand skickar ingen information till några nätverkssystem. Inspelade steg finns bara i programmet och i filer som användaren själv sparar. Ingen telemetri, ingen statistik, inga uppdateringskontroller.

This program will not transfer any information to other networked systems. Recorded steps exist only in the program and in files the user chooses to save.