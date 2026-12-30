# DiskTrawler

*Discover what’s taking up space.*

Ett verktyg från [Rossolution](https://www.rossolution.se/).

Ett svenskt Windows-program för att se vilka mappar och filer som tar utrymme. Byggt med C# och Windows Forms, utan externa paket.

## Starta

Version **0.1.3** är en förhandsversion för Windows x64. Den rättar övermålade mapprader vid navigering och bevarar trädets rullposition under liveuppdatering. En båtikon visas i titelraden, aktivitetsfältet och programfilen. Tidigare krasch- och layoutfixar ingår. Packa upp den nedladdade ZIP-filen och öppna `DiskTrawler.exe`. Ingen installation behövs. Programfilen är inte digitalt signerad.

Öppna `dist\DiskTrawler.exe`. Välj en volym i listan eller välj en mapp, och tryck **Skanna**. Du kan också skriva en lokal sökväg eller UNC-sökväg direkt i fältet.

Tidigare versioner hette TreeSizer. Den aktuella versionen heter **DiskTrawler** och innehåller löpande storlekar under skanning. Rossolution-länken i sidfoten öppnar webbplatsen i din standardwebbläsare.

## Utseende

Det nya gränssnittet följer de godkända bildförslagen: kompakt disköversikt, mappträd med storleksindikatorer, treemap, detaljtabell och en liten trålarikon. **Ljust** och **Mörkt** finns uppe till höger. Ljust tema använder varmvit och salvia; mörkt tema använder mjuk kolgrå och dämpat stålblått. Även diagram, tabellrubriker, markeringar och knappar byter färg.

Du kan växla tema under skanning. Skanningen fortsätter och vald mapp, sökfilter och vy behålls. Temavalet sparas i `%LOCALAPPDATA%\Rossolution\DiskTrawler\theme.txt` och läses nästa gång programmet startas. Första starten använder ljust tema. Inga skanningsresultat sparas i temafilen.

* Mappträdet, tabellen och graferna navigerar tillsammans. Klicka på en mapp i grafen eller dubbelklicka i tabellen för att gå nedåt. **Upp** går till föräldern.
* Under skanning visas hittills hittade storlekar direkt. Mappträd, tabell och grafer uppdateras ungefär var 600:e millisekund, med de största objekten överst. Du kan navigera i redan upptäckta mappar medan inventeringen fortsätter; vald mapp behålls när storleksordningen ändras.
* **Treemap** visar den aktuella mappens direkta innehåll med ytor proportionella mot storlek. Över 59 objekt samlas resterande i **Övriga**. Håll pekaren över en ruta för sökväg och storlek.
* **Staplar** visar de 12 största objekten i aktuell mapp.
* **Filtyper** summerar filer rekursivt i den valda mappen. Grafen visar de 12 största filtyperna; tabellen visar alla.
* **Största filer** visar upp till 1 000 filer under den valda mappen. Grafen visar de 12 största. Sökning görs före gränsen på 1 000.
* Sökfältet filtrerar namn och sökväg i den aktuella vyn. I mappvyerna filtreras direkta barn; i filvyn söks hela underträdet. Klicka på en kolumnrubrik för att sortera tabellen.
* **Visa i Utforskaren** markerar vald fil eller mapp. Inga filer raderas eller ändras av DiskTrawler.
* **Exportera CSV** exporterar hela skanningen, oberoende av aktuell vy och filter, med exakta bytevärden och UTF-8 för Excel. Mappstorlekar är redan summerade: summera inte mapp- och filrader tillsammans.
* **Avbryt** behåller hittills insamlade resultat, tydligt märkta som delresultat. Klicka på statusraden efter skanning för att läsa loggen över överhoppade sökvägar (högst 1 000 loggrader).

## Storlekar och begränsningar

Storlekar avser **logisk filstorlek**, med binära enheter (1 GiB = 1 073 741 824 byte). Detta är inte samma sak som fysiskt allokerat diskutrymme. Hårda länkar räknas per sökväg; komprimering, glesa filer och filsystemets metadata kan ge skillnader mot volymens använda utrymme. Volymraden visar Windows uppgift om använt och tillgängligt utrymme.

Symboliska länkar, junctions och andra återanalyspunkter hoppas över för att undvika loopar, dubbelräkning och att molnfiler hämtas. Skyddade/otillgängliga objekt hoppas över och loggas. Skanningen är inte en ögonblicksbild; filer kan ändras medan den pågår. Resultatet lagras i minnet och mycket stora volymer kan kräva mycket RAM. Under skanning är storlekar preliminära och växer i takt med att fler filer upptäcks, även i föräldramappar. Mappträd, listor och grafer uppdateras löpande; framsteg och aktuell sökväg visas i statusraden.

Programmet kräver 64-bitars Windows med .NET Framework 4.8 (normalt tillgängligt i Windows 10/11). Ingen installation eller administratörsbehörighet behövs. Att köra som administratör kan ge åtkomst till fler mappar men behövs inte för vanlig användning.

Den här versionen innehåller inte dubblettsökning, historiska jämförelser, schemaläggning eller radering.

## Bygga och kontrollera

Kör i PowerShell från projektmappen:

```powershell
.\build.ps1
.\test.ps1
```

Om programfilen redan används kan en separat version byggas med `./build.ps1 -OutputName DiskTrawler-new.exe`.

Skapa en kontrollerad nedladdningsversion med `./package.ps1`. Skriptet bygger appen, kör testerna och skapar ZIP och SHA-256-kontrollsummor under `release/`. Bara DiskTrawler och dess läsanvisningar ingår i ZIP-filen.

`assets/DiskTrawler.ico` innehåller båtikonen i storlekarna 16–256 pixlar. Den byggs in i EXE-filen och behöver inte distribueras separat. Ikonen kan återskapas från appens befintliga båtritning med `./tools/build-icon.ps1`.

## Publicera nya versioner

Öppna **Actions → Build and release → Run workflow** på GitHub. Välj den branch som ska publiceras (normalt `main`), ange exempelvis `0.1.1`, kryssa i **publish** och låt **prerelease** vara ikryssad för en förhandsversion. Kör arbetsflödet. Inga filer behöver laddas upp manuellt.

GitHub bygger och testar appen, stämplar EXE och läsanvisning med versionsnumret, skapar en ZIP och kontrollsummor samt publicerar releasen först när alla tre filer har laddats upp och verifierats. Befintliga publicerade releaser skrivs inte över. Ett avbrutet utkast kan återupptas genom att köra samma version från samma commit igen.

Alternativt kan en tagg som `v0.1.1` pushas. Taggar med huvudversion 0 publiceras som förhandsversioner; huvudversion 1 och högre publiceras som vanliga releaser. Versioner använder formatet `major.minor.patch`. Värdena måste vara mellan 0 och 65534 för Windows versionsmetadata.

En publicering kan också startas via en commit på `main` vars första meddelanderad är exakt `release: v0.1.3` (byt till numret i `VERSION`). Det gör det möjligt att starta publicering via GitHub-anslutningar som kan skriva kod men saknar manuell Actions-start. Meddelandet måste matcha `VERSION`; huvudversion 0 blir en förhandsversion. Övriga commitmeddelanden startar endast byggning och tester.

Vanliga pushar till `main`, pull requests och manuella körningar utan **publish** bygger och testar utan att skapa en release. För lokala byggen används `VERSION`, eller exempelvis `./package.ps1 -Version 0.1.1`. Versionsfilen kan uppdateras när en ny utvecklingsversion börjar.

Rossolutions nedladdningssida hittar automatiskt den högsta publicerade versionen med ZIP, EXE och kontrollsummor, inklusive förhandsversioner. Den använder GitHubs publika API och behöver varken ny webbpublicering eller någon token. Vid tillfälliga API-fel finns en tydligt markerad reservlänk till den tidigare verifierade versionen och en länk till alla releaser.

Byggskriptet använder Windows inbyggda .NET Framework-kompilator. Testerna skapar en isolerad temporär mapp och kontrollerar summering, filtyper, sortering, CSV, avbrott, löpande visning, omordning i träd/lista/graf och bevarad navigering. De skannar inte dina volymer.

Testerna kontrollerar också temaväxling, sparat temaval, bevarad navigering/filter/vy och kontrast för text mot bakgrund, knappar och diagram (minst 4,5:1 för de definierade färgparen). Det är färgkontroller, inte en fullständig tillgänglighetsgranskning. Tematesterna använder en separat temporär inställningsfil och ändrar inte ditt personliga temaval.

`./test.ps1 -Gui` öppnar dessutom testfönstret kort och sparar renderingar av båda teman under `test-output`. Standardtestet öppnar inget synligt programfönster. `Appearance.cs` innehåller teman och ritade kontroller; `app.manifest` aktiverar stöd för skärmskalning.

Funktionsinspiration: [TreeSize funktioner](https://www.jam-software.com/treesize/features.shtml) och [visuell genomgång](https://www.jam-software.com/treesize/screens.shtml). DiskTrawler är ett fristående projekt.
