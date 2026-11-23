# GreenLoot

Aplicație web de voluntariat pentru acțiuni de ecologizare, cu componentă de gamification.
Proiect pentru cursul **Ingineria programării**, echipa 30: Moroianu Alexia, Răduț Daria, Tănase Cezar.

## Arhitectură (conform Raportului de proiectare)

| Componentă | Tehnologie | Folder |
|---|---|---|
| Client | Angular + Angular Material | `client/` |
| Server | ASP.NET Core Web API (.NET 10), Clean Architecture | `server/` |
| Bază de date | MySQL 8.4 (Pomelo + EF Core 9), în Docker | `server/docker-compose.yml` |

Serverul are patru straturi, cu dependențele orientate spre Domain:

```
server/
  GreenLoot.Api             controllere REST, configurare, pornire
  GreenLoot.Application     cazuri de utilizare și servicii
  GreenLoot.Domain          entități și reguli de domeniu (fără dependențe externe)
  GreenLoot.Infrastructure  EF Core, Identity, MySQL, migrații
  docker-compose.*          API + MySQL pentru development
```

## Pornire locală

**Necesar:** Visual Studio (cu .NET 10), Docker Desktop, Node.js LTS, Git.

### Serverul (API + baza de date)
1. Pornește **Docker Desktop**.
2. Deschide `server/GreenLoot.slnx` în Visual Studio.
3. Proiectul de start este **docker-compose**. Apasă **Run**.
   - pornesc containerele `db` (MySQL) și `greenloot.api`;
   - la prima pornire MySQL are nevoie de 20–30 de secunde;
   - API-ul aplică singur migrațiile;
   - se deschide **Scalar** (`/scalar/v1`), pagina unde se văd și se testează endpoint-urile API-ului.

### Clientul (Angular)
```
cd client
npm install
npx ng serve --open
```
Aplicația se deschide pe `http://localhost:4200`.

### Baza de date din DataGrip
| Câmp | Valoare |
|---|---|
| Host | `localhost` |
| Port | **3307** (nu 3306, ca să nu intre în conflict cu un MySQL instalat local) |
| Database | `greenloot` |
| User / Password | `greenloot` / `greenloot_dev` |

Dacă tabelele nu apar: proprietățile conexiunii → tab-ul **Schemas** → bifează `greenloot`.

### Migrații (Package Manager Console)
Proiectul de start este docker-compose, deci proiectele se dau explicit:
```
Add-Migration NumeMigratie -Project GreenLoot.Infrastructure -StartupProject GreenLoot.Api -OutputDir Persistence/Migrations
```
Migrațiile se aplică automat la următorul Run.

## Decizii și abateri față de raport

| Subiect | Decizie | Motiv |
|---|---|---|
| .NET | .NET 10 în loc de .NET 8 | .NET 8 nu mai are suport din noiembrie 2026 |
| Provider MySQL | Pomelo 9 + EF Core 9 (nu 10) | Pomelo nu are versiune pentru EF Core 10; Pomelo e providerul din raport |
| MySqlConnector | fixat pe 2.6.2 | versiunea 2.4.0 adusă de Pomelo are o vulnerabilitate cunoscută |
| Utilizator | ASP.NET Core Identity, tabela redenumită `utilizator` | parole, login și token gata făcute |
| Roluri | coloana `rol` pe utilizator (un singur rol per cont), chei compuse `(utilizator_id, rol)` în profiluri | exact ca în raport (6.1, 6.3); nu folosim tabelele de roluri din Identity |
| Nume în baza de date | snake_case (`profil_voluntar`, `nr_locuri`) | ca în raport |
| Reprezentarea progresului | **Varianta B**: containerul SGR pentru voluntar; coordonatorul păstrează „pădurea organizației” și rangurile | regulile (XP, praguri, bonusuri, insigne, scor) rămân identice; se schimbă doar aspectul |
| `specie_copac` | scos din `profil_voluntar` | nu mai există copac la voluntar (varianta B) |

## Mod de lucru cu Git

Branch-ul `main` este **protejat** (ruleset `protect-main`):
- nu se poate face `push` direct pe `main`;
- orice modificare intră prin **Pull Request** și are nevoie de **1 aprobare** de la un coleg;
- `force push` și ștergerea branch-ului `main` sunt blocate.

### Pașii pentru o funcționalitate nouă
1. Pornește de la ultima versiune a lui `main`:
```
   git checkout main
   git pull
```
2. Creează un branch: `git checkout -b feature/nume-scurt` (ex. `feature/lista-actiuni`, `fix/inscriere-dubla`).
3. Fă commit-uri mici, cu mesaje clare:
```
   git add .
   git commit -m "Adauga pagina cu lista de actiuni"
```
4. Urcă branch-ul: `git push -u origin feature/nume-scurt`.
5. Pe GitHub: **Compare & pull request**. Pune un titlu, o descriere (ce s-a făcut și cum se testează) și un coleg la **Reviewers**.
6. Colegul verifică în **Files changed** și dă **Approve** sau **Request changes**. Modificările cerute se fac pe același branch, cu `commit` și `push`.
7. După aprobare: **Merge pull request**, apoi **Delete branch**.
8. Local: `git checkout main` și `git pull`.

### Reguli în echipă
- Un branch = o funcționalitate. Nu amestecăm mai multe lucruri într-un PR.
- Înainte de PR, verifică că proiectul compilează și pornește.
- **Commit des.** Ce nu e în Git se poate pierde.
- **Migrațiile EF** le anunțăm în echipă înainte. Două migrații create în paralel intră în conflict.
- Nu urcăm parole reale, chei API, `node_modules/`, `bin/`, `obj/`, `.vs/`.

---

## Sprint 1 (18–27 noiembrie 2026)

**Scop:** familiarizare și prima înscriere.
**Obiective:** A1–A3; P1–P3, P5.
**Demo la final:** autentificare → găsirea unei acțiuni → înscriere; în profil apare containerul SGR în etapa 1.

### Configurare (D1, P1, P5)
- [x] Repo GitHub privat, `.gitignore`, protecție pe `main` (PR + 1 aprobare)
- [x] Proiect ASP.NET Core Web API pe .NET 10, cu cele 4 straturi din raport
- [x] Proiect Angular cu Angular Material
- [x] API rulat în Docker, pe https
- [x] Docker Compose: API + MySQL pornesc împreună din Visual Studio
- [ ] Colegii adăugați ca colaboratori și proiectul pornit pe toate laptopurile
- [ ] Board de sarcini (GitHub Projects)

### Baza de date (P1, P2)
- [x] Entitățile pentru Sprint 1–2: regiune, oraș, instituție, utilizator, profil voluntar / coordonator, material, acțiune, acțiune–material, înscriere
- [x] Constrângeri CHECK, chei compuse pentru roluri, indecși din raport (6.6)
- [x] Date fixe: 4 regiuni, 9 orașe, 5 materiale
- [x] Prima migrație aplicată în MySQL; `GET /api/regiuni` întoarce regiunile și orașele din baza de date
- [ ] Populația regiunilor (pentru clasamentele per capita)
- [ ] Date demonstrative: cont admin, cont coordonator, câteva acțiuni

### Învățare (L1)
- [ ] Familiarizare cu Scrum (roluri, ceremonii, backlog)
- [ ] Exemplu simplu client–API: Angular cere `/api/regiuni` și afișează lista

### Analiză (AP1)
- [ ] Clarificarea fluxului de participare și validare
- [ ] Backlog actualizat pentru Sprint 1–2

### A1. Cont și autentificare (I1, P3)
- [ ] Înregistrare (nume, e-mail, parolă, oraș, consimțământ GDPR) și login cu token
- [ ] Rol pe cont (VOLUNTAR / COORDONATOR / ADMIN), cu profilul corespunzător creat automat
- [ ] Endpoint-uri protejate pe roluri
- [ ] Ecranul W01 în Angular și gărzile de rută pe roluri

### A2. Găsirea acțiunilor (I2)
- [ ] `GET /api/actiuni` cu filtre (regiune / oraș, perioadă, material, locuri libere) și paginare
- [ ] `GET /api/actiuni/{slug}`: pagina acțiunii, accesibilă și fără cont
- [ ] Ecranele W02 (listă) și W03 (detalii) în Angular

### A3. Înscriere și retragere (I2, P3)
- [ ] `POST` / `DELETE /api/actiuni/{id}/inscrieri`
- [ ] Reguli pe server: acțiune APROBATĂ și neîncepută, locuri libere (fără depășire la înscrieri simultane), fără suprapunere cu alte înscrieri
- [ ] Ecranul W06 „Acțiunile mele”
- [ ] Containerul SGR în etapa 1 pe profilul voluntarului

### Verificare (T1, C1)
- [ ] Teste manuale în browser: operațiile uzuale reușesc; datele lipsă și accesul nepermis sunt semnalate
- [ ] Demo: autentificare → găsirea unei acțiuni → înscriere
- [ ] Review și retrospectivă cu Scrum Masterii
