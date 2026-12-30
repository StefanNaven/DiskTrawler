# DiskTrawler 0.1.3

Förbättrar responsen under skanning av breda mappar, till exempel WinSxS: automatisk sortering vid varje nodinläggning är avstängd, endast ändrade nodtexter uppdateras och omordning flyttar enbart berörda noder. Detaljtabellen uppdateras i en omgång och skanningens avslutande sortering låser en mapp i taget.

Rättar mapprader som målas över vid navigering och rullning. Osynliga noder ritas inte och varje nods ritning begränsas till sin egen rad. Liveuppdateringar bevarar rullpositionen inom trädets rullgränser och navigering skyddas mot återinträde.

Båtikonen från gränssnittet finns nu också inbyggd i programfilen, fönstrets titelrad och aktivitetsfältet, med storlekar från 16 till 256 pixlar.

Regressionstester täcker osynliga noder, 200 navigeringar med liveuppdatering/omordning/hopfällning i båda teman och inläsning av ikonresurser.

## DiskTrawler 0.1.2

Rättar kapade knappar, sökvägsfält och mappnavigering. Layoutraderna får nu uttryckliga radhöjder så att kontrollerna ryms. Sökvägskolumnen fyller tabellens lediga bredd.

Layouttester kontrollerar att alla tabellayoutkontroller ryms vid tre fönsterstorlekar och skalningsfaktorerna 100, 125, 150 och 200 procent.

## DiskTrawler 0.1.1

Rättar en krasch i mappträdets storleksstaplar när en liten mapp utgör en mycket liten andel av en stor disk. Ritningen hoppar nu över områden mindre än en pixel och hanterar tomma eller ogiltiga mått. Mappens storlek visas fortfarande i text.

Regressionstest återskapar det tidigare felet med en enbytesmapp på en disk med 1 TB logisk filstorlek och kontrollerar båda teman, ogiltiga mått, radier och vanlig ritning.

## DiskTrawler 0.1.0

Första versionsmärkta förhandsversionen av Rossolutions diskverktyg, tidigare kallat TreeSizer.

- Skanna en volym, mapp eller UNC-sökväg med löpande storlekar.
- Utforska mappträd, treemap, staplar, filtyper och största filer.
- Filtrera, sortera och exportera skanningen till CSV.
- Växla mellan ljust och mörkt tema och behåll temavalet.
- Avbryt skanningen och behåll delresultaten.

Packa upp `DiskTrawler-windows-x64.zip` och starta `DiskTrawler.exe`.
Kräver Windows 10/11 x64 och .NET Framework 4.8. Ingen installation behövs.
Programfilen är inte digitalt signerad.

Storlekar avser logisk filstorlek. Länkar och otillgängliga objekt hoppas över och loggas. Appen ändrar inga skannade filer. Se README för fler begränsningar.
