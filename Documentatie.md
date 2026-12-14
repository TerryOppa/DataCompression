# DataCompression — documentația miniaplicației

## Scop

DataCompression este o aplicație Windows Forms, scrisă în C# și .NET 10. Comprimă fișiere fără pierderi și compară două moduri de lucru: comprimarea bucăților pe rând și comprimarea mai multor bucăți în același timp.

## Pornire și utilizare

Deschide `DataCompression.slnx` în Visual Studio, selectează **Release** și apasă **Ctrl+F5**. Ai nevoie de SDK-ul .NET 10 și de volumul de lucru **.NET desktop development**.

| Tab | Ce faci | Ce obții |
| --- | --- | --- |
| **Compresie** | Alegi fișierul, destinația `.pdc` și numărul de fire. Apeși **Comprimă**. | Arhiva, timpul, dimensiunile și procentul de reducere. |
| **Decompresie** | Alegi arhiva și o destinație nouă. Apeși **Decomprimă**. | Fișierul restaurat, timpul și confirmarea verificării SHA-256. |
| **Benchmark** | Alegi un fișier și apeși **Rulează benchmark**. Poți apoi folosi **Exportă CSV**. | Un tabel și un grafic cu timpii, plus posibilitatea de a salva toate măsurătorile. |

Pentru o demonstrație rapidă, comprimă un TXT, apoi restaurează-l sub alt nume și arată mesajul de verificare SHA-256. Pentru comparația de viteză, folosește un fișier de câteva zeci de MiB, astfel încât programul să aibă suficiente bucăți de procesat în paralel.

## Implementare

Programul împarte fișierul în bucăți de 256 KiB. Fiecare bucată se comprimă separat cu GZip, iar rezultatele sunt scrise în ordinea inițială, chiar dacă unele bucăți termină mai repede. La restaurare, programul compară amprenta digitală a fișierului refăcut cu amprenta păstrată în arhivă. Această verificare folosește SHA-256.

`Program.cs` pornește aplicația Windows Forms, iar `MainForm.cs` construiește cele trei tab-uri. Operațiile pe fișiere și benchmark-ul rulează prin `Task.Run`. Bara de stare arată progresul, iar rezultatele sunt afișate pe firul interfeței după `await`. Graficul trasează câte o bară pentru fiecare mediană cu metodele de desenare WinForms.

`PdcArchive.cs` citește sursa în blocuri de 256 KiB și comprimă fiecare bloc cu `GZipStream` și `CompressionLevel.Optimal`. Cu 1 thread, blocurile sunt comprimate într-o buclă. Cu mai multe thread-uri, `Parallel.For` distribuie blocurile din lot, cu limita de paralelism aleasă. Compresia păstrează în memorie cel mult un lot de blocuri și rezultatele lui, indiferent de mărimea fișierului.

Arhiva începe cu semnătura ASCII `PDC1`, lungimea originală pe 8 octeți și dimensiunea blocului pe 4 octeți. Fiecare bloc conține lungimea sa comprimată pe 4 octeți, urmată de datele GZip. Numerele sunt little-endian. Ultimii 32 de octeți conțin SHA-256 al datelor originale. Arhiva pentru o sursă goală conține doar antetul și amprenta.

Decompresia parcurge blocurile în ordine și calculează SHA-256 incremental pe datele restaurate. Rezultatul este mutat la destinația finală după validarea amprentei și a structurii arhivei. Destinațiile existente sunt refuzate.

## Metodologie

`Benchmark.cs` folosește aceeași funcție de compresie, sursă, dimensiune de bloc, nivel GZip și mărime a lotului pentru toate cele cinci configurații. Face câte o încălzire, apoi cinci rulări măsurate pentru fiecare configurație, cu ordinea rotită între runde. Timpul măsoară compresia completă, de la deschiderea sursei până la publicarea arhivei, inclusiv citirea, SHA-256 și scrierea. În interfața WinForms, arhivele de probă sunt create în directorul temporar Windows. Ștergerea lor și exportul CSV au loc în afara cronometrării.

Accelerarea este mediana timpilor cu 1 thread împărțită la mediana timpilor configurației analizate. Reducerea este `100 × (1 − octeți arhivă / octeți sursă)`. Poate fi negativă pentru date greu de comprimat sau fișiere mici. La o sursă goală, reducerea este nedefinită.

## Verificări Release

Versiunea WinForms a fost verificată în Release cu un fișier binar de 2 MiB și 17 octeți. Testul a declanșat acțiunile formularului pentru compresie cu 4 thread-uri, decompresie și benchmark. A comparat independent SHA-256 al sursei și al fișierului restaurat și a verificat cele cinci rânduri din tabel. Exportul CSV a fost testat separat, cu verificarea celor 25 de rânduri și a refuzului de a suprascrie un CSV existent.

### Verificări din versiunea de consolă

Au fost restaurate fișiere de 0 octeți, 30 de octeți și 64 MiB, cu arhive produse atât cu 1 thread, cât și cu 4. SHA-256 calculat separat cu `Get-FileHash` a coincis cu cel al sursei în toate cele șase restaurări. Arhivele celor două moduri au fost identice pentru fiecare sursă. O arhivă cu SHA-256 modificat a fost respinsă fără a publica destinația, iar încercările de a folosi destinații existente au fost respinse.

## Rezultate măsurate în versiunea de consolă

Rularea a avut loc pe Windows, cu Intel Core i5-14400F și 16 procesoare logice vizibile procesului. Proiectul a fost compilat în Release cu SDK-ul 11.0.100, pentru ținta `net10.0`, și rulat pe .NET 10.0.15. Sursa sintetică de 64 MiB a alternat 128 de blocuri pseudoaleatoare produse cu `Random(2026)` și 128 de blocuri ASCII formate prin repetarea textului `Data Compression - bloc repetitiv.` până la 256 KiB. CSV-ul include amprenta sursei și toate cele 25 de măsurători.

| Thread-uri | Mediană (ms) | Accelerare |
| ---: | ---: | ---: |
| 1 | 3463,52 | 1,00× |
| 2 | 2243,23 | 1,54× |
| 4 | 1761,72 | 1,97× |
| 8 | 1666,84 | 2,08× |
| 12 | 1508,61 | 2,30× |

Toate configurațiile au produs arhive de 33.789.249 octeți, cu o reducere de 49,65%. Blocurile repetitive se comprimă ușor, iar cele pseudoaleatoare își păstrează aproximativ dimensiunea. Pe această intrare, 12 thread-uri au dat cea mai mică mediană. Câștigul a fost subliniar, deoarece citirea, calculul SHA-256 și scrierea sunt secvențiale, iar distribuirea și sincronizarea blocurilor au un cost. Timpii pot varia în funcție de fișier, procesor, disc și încărcarea sistemului.

[Rezultatele experimentale în format CSV](rezultate-benchmark.csv)
