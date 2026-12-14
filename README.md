# DataCompression

Aplicație Windows Forms în C# și .NET 10 pentru tema universitară „Compresia paralelă a datelor”. Comprimă fără pierderi fișiere de orice tip, inclusiv TXT, PDF, JPG și MP4.

## Pornire din Visual Studio

1. În Visual Studio cu suport pentru .NET 10, instalează volumul de lucru **.NET desktop development** și SDK-ul .NET 10.
2. Deschide `DataCompression.slnx` și selectează configurația **Release**.
3. Pornește proiectul **DataCompression** cu **Ctrl+F5**. Pentru depanare, folosește **F5**.

Poți porni aplicația și din PowerShell, din directorul proiectului:

```powershell
dotnet build -c Release
dotnet run -c Release --no-build
```

## Tab-uri

1. **Compresie** — apasă **Alege…** pentru sursă și **Salvează ca…** pentru arhiva `.pdc`. Selectează modul secvențial (1 thread) sau paralel (2, 4, 8 ori 12), apoi apasă **Comprimă**. Rezultatul arată timpul, dimensiunile și reducerea.
2. **Decompresie** — alege arhiva și o destinație nouă, de exemplu `text-restaurat.txt`. Apasă **Decomprimă**. Aplicația salvează rezultatul după verificarea SHA-256 și afișează amprenta și timpul.
3. **Benchmark** — alege un fișier și apasă **Rulează benchmark**. Aplicația face o încălzire și cinci măsurători pentru fiecare dintre configurațiile cu 1, 2, 4, 8 și 12 thread-uri. Rezultatele apar în tabel și în grafic. **Exportă CSV** salvează toate măsurătorile într-un fișier nou.

Destinațiile trebuie să aibă nume libere. Fișierele sursă sunt deschise doar pentru citire. Versiunea curentă folosește formatul PDC1, incompatibil cu arhivele create de prototip.

## Demonstrație

1. Comprimă un TXT cu 1 thread, apoi cu 4 thread-uri, folosind două nume de arhivă.
2. Restaurează una dintre arhive și compară amprentele din PowerShell.

   ```powershell
   Get-FileHash -Algorithm SHA256 .\text.txt, .\text-restaurat.txt
   ```

3. Deschide [rezultatele măsurate](rezultate-benchmark.csv) și prezintă mediana pentru fiecare configurație. Pentru o rulare în sală, alege un fișier de câteva zeci de MiB și un nume CSV nou.

Detaliile formatului, metodologia și interpretarea sunt în [Documentatie.md](Documentatie.md).
