# GreenLoot

Aplicație web de voluntariat pentru acțiuni de ecologizare, cu componentă de gamification.
Proiect pentru cursul **Ingineria programării**, echipa 30: Moroianu Alexia, Răduț Daria, Tănase Cezar.

## Tehnologii

- **ASP.NET Core 10** cu **Razor Pages** (interfața, generată pe server)
- **ASP.NET Core Identity** (conturi, autentificare, roluri)
- **Entity Framework Core** + **PostgreSQL 17** (rulat în Docker)
- Endpoint-uri API (JSON) doar pentru componentele interactive de mai târziu (hartă, QR, animații)

> Regula de lucru: **Razor Pages pentru orice ecran, API doar pentru ce consumă JavaScript.**

## Pornire locală

**Necesar:** Visual Studio (cu .NET 10), Docker Desktop, Git.

1. Clonează repo-ul:
   ```
   git clone https://github.com/ilaria1903/GreenLoot.git
   ```
2. Pornește Docker Desktop, apoi, din folderul repo-ului, pornește baza de date:
   ```
   docker compose up -d
   ```
   Baza de date ascultă pe portul **5433** (nu 5432), ca să nu intre în conflict cu un PostgreSQL instalat local.
3. Deschide `GreenLoot.slnx` în Visual Studio.
4. În **Tools → NuGet Package Manager → Package Manager Console**:
   ```
   Update-Database
   ```
5. Selectează profilul **https** (nu „Container”) și pornește aplicația.

Comenzi utile:
- `docker compose down`: oprește baza de date (datele rămân)
- `docker compose down -v`: oprește și **șterge** datele (după aceea rulezi din nou `Update-Database`)

## Mod de lucru cu Git

- Nu facem push direct pe `main`.
- Fiecare lucrează pe un branch (`feature/nume-functionalitate`) și deschide un Pull Request.
- Migrațiile EF (`Add-Migration`) le anunțăm în echipă înainte, ca să evităm conflictele.

---

## Sprint 1 (18–27 noiembrie 2026)

**Scop:** familiarizare și prima înscriere.
**Obiective:** A1–A3; P1–P3, P5.
**Demo la final:** autentificare → găsirea unei acțiuni → înscriere.

### Configurare (D1, P1, P5)
- [x] Repo GitHub privat + `.gitignore`
- [x] Proiect ASP.NET Core Razor Pages pe .NET 10
- [x] PostgreSQL în Docker (`docker-compose.yml`)
- [x] EF Core trecut de pe SQL Server pe PostgreSQL (Npgsql)
- [x] Prima migrație (`InitialIdentity`) aplicată
- [ ] Colegii adăugați ca colaboratori și proiectul pornit pe toate laptopurile
- [ ] Protecție pe branch-ul `main` (doar prin Pull Request)
- [ ] Board de sarcini (GitHub Projects)

### Învățare (L1)
- [ ] Familiarizare cu Scrum (roluri, ceremonii, backlog)
- [ ] Exemplu simplu: pagină Razor → service → bază de date

### Analiză (AP1)
- [ ] Clarificarea fluxului de participare și validare
- [ ] Backlog actualizat pentru Sprint 1–2

### A1. Cont și autentificare (I1, P3)
- [x] Înregistrare și login (Identity)
- [ ] Rolurile **Voluntar**, **Coordonator**, **Administrator**
- [ ] Rol atribuit la înregistrare (implicit Voluntar)
- [ ] Cont de administrator creat automat (seed)
- [ ] Pagini protejate pe roluri (`[Authorize(Roles = ...)]`)

### A2. Găsirea acțiunilor (I2)
- [ ] Entitatea `Action` (titlu, descriere, dată, locație, regiune, tip material, nr. locuri, coordonator)
- [ ] Migrație pentru `Action`
- [ ] Date demonstrative: câteva acțiuni de test (seed)
- [ ] Pagina cu lista de acțiuni
- [ ] Filtre: regiune, dată, tip de material
- [ ] Pagina de detalii a unei acțiuni

### A3. Înscriere și retragere (I2, P3)
- [ ] Entitatea `Enrollment` (voluntar, acțiune, data înscrierii, status)
- [ ] Buton de înscriere pe pagina acțiunii (doar pentru voluntari logați)
- [ ] Retragere din acțiune
- [ ] Fără înscrieri duble și fără înscriere peste numărul de locuri
- [ ] Pagina „Acțiunile mele”

### Separarea pe straturi (P2)
- [ ] Structură: `Pages/` → `Services/` → `Data/` (logica nu stă în pagini)

### Verificare (T1, C1)
- [ ] Teste manuale în browser: operațiile uzuale reușesc; datele lipsă și accesul nepermis sunt semnalate
- [ ] Demo: autentificare → găsirea unei acțiuni → înscriere
- [ ] Review și retrospectivă cu Scrum Masterii

---

## Decizii tehnice

| Decizie | Motiv |
|---|---|
| Razor Pages în loc de Angular + REST API | Aplicația are în principal ecrane de tip formular, listă sau detalii. Componentele interactive (hartă, QR, animații) se fac cu JavaScript pe pagină plus câteva endpoint-uri API. |
| PostgreSQL în Docker | Aceeași bază de date la toți, fără instalare manuală. Pregătește și Docker Compose pentru demo (P5, D2). |
| Port 5433 pentru baza de date | Evită conflictul cu un PostgreSQL instalat direct pe Windows. |

> ⚠️ Raportul de planificare menționează încă Angular și MySQL. Trebuie actualizat împreună cu Scrum Masterii.
