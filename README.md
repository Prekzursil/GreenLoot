# GreenLoot

Aplicație web de voluntariat pentru acțiuni de ecologizare, cu componentă de gamification.
Proiect pentru cursul **Ingineria programării**, echipa 30: Moroianu Alexia, Răduț Daria, Tănase Cezar.

## Unde suntem acum (Sprint 1, 24 noiembrie 2026)

| Gata | În lucru |
|---|---|
| Arhitectura din raport: client Angular + Web API pe 4 straturi + MySQL în Docker | A1 – înregistrare și login cu token (Cezar) |
| Baza de date pentru Sprint 1–2, cu regulile din raport (CHECK-uri, chei compuse pentru roluri) | A2 – endpoint-urile pentru acțiuni (Daria) |
| Date demo create automat (conturi pentru fiecare rol, instituții, acțiuni) | A3 – înscriere și retragere (Daria) |
| Interfața: meniu responsive, lista de acțiuni cu filtre (W02), detaliile acțiunii (W03), „Containerul meu” în etapa 1 (W04) | W06 – „Acțiunile mele” (Daria) |

Lista și detaliile acțiunilor afișează deocamdată **date de test** din Angular, identice cu datele demo din baza de date. Trec pe datele reale imediat ce e gata `GET /api/actiuni` (vezi „Angular și API-ul” mai jos).

## Capturi de ecran

**W02 – lista acțiunilor**, cu filtre pe regiune, oraș și perioadă (fiecare se poate schimba sau șterge separat), păstrate în URL:

![Lista acțiunilor](docs/capturi/w02-lista-actiuni.png)

![Lista filtrată](docs/capturi/w02-filtre.png)

**W03 – detaliile unei acțiuni**, accesibile și fără cont prin linkul direct `/a/{slug}`:

![Detaliile acțiunii](docs/capturi/w03-detalii-actiune.png)

**W04 – „Containerul meu”**: progresul voluntarului ca un container SGR (varianta B), în etapa 1 (cont nou, container gol):

![Containerul meu SGR](docs/capturi/w04-containerul-meu.png)

**Pe telefon**: meniul se mută într-un panou lateral, iar pe pagina acțiunii cardul cu data și înscrierea urcă primul:

![Aplicația pe telefon](docs/capturi/telefon.png)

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

Regula pentru server: **controllerul** primește cererea și răspunde; **logica** stă în `GreenLoot.Application` și accesează baza de date prin interfața `IGreenLootDbContext`; **implementarea** (EF Core, Identity, MySQL) stă în `GreenLoot.Infrastructure`; **entitățile** stau în `GreenLoot.Domain`.

Clientul Angular:

```
client/src/app/
  app.ts, app.html           meniul (bară sus pe desktop, panou lateral pe telefon)
  app.routes.ts              rutele tuturor ecranelor
  app.config.ts              HttpClient, limba română, calendarul, paginarea în română
  core/
    models/                  contractele cu API-ul (actiune.ts, regiune.ts, progres.ts)
    api/                     serviciile care apelează API-ul (+ datele de test)
    util/                    culorile materialelor, „Înapoi” care păstrează filtrele etc.
  features/                  câte un folder pe ecran
    actiuni/lista-actiuni    W02
    actiuni/detalii-actiune  W03
    containerul-meu          W04 (containerul SGR)
    auth/                    W01 (Cezar)
    actiunile-mele           W06 (Daria)
```

| Adresă | Ecran |
|---|---|
| `/` | W02 – lista acțiunilor |
| `/a/{slug}` | W03 – detaliile unei acțiuni (link direct, fără cont) |
| `/autentificare`, `/inregistrare` | W01 |
| `/actiunile-mele` | W06 |
| `/containerul-meu` | W04 |

## Pornire locală (prima dată)

### 1. Ce trebuie instalat
| Program | Detalii |
|---|---|
| **Git** | https://git-scm.com |
| **Visual Studio 2022/2026** | la instalare, bifează workload-ul **ASP.NET and web development** (include .NET 10 SDK și Container Tools) |
| **Docker Desktop** | https://www.docker.com/products/docker-desktop; pe Windows cere **WSL 2** (dacă se plânge: `wsl --update` în PowerShell ca Administrator) |
| **Node.js LTS** | https://nodejs.org (versiunea LTS) |
| **DataGrip** (opțional) | pentru a vedea baza de date |

Verificare, într-un terminal:
```
git --version
dotnet --list-sdks      (trebuie să apară o versiune 10.x)
docker --version
node -v
```

### 2. Acces la repo și clonare
1. Acceptă invitația de colaborator primită pe e-mail / GitHub.
2. Clonează repo-ul:
   ```
   cd C:\Users\<user>\source\repos
   git clone https://github.com/ilaria1903/GreenLoot.git
   cd GreenLoot
   ```
3. O singură dată pe laptop (terminațiile de linie Windows / Linux):
   ```
   git config --global core.autocrlf true
   ```

### 3. Certificatul HTTPS de development
O singură dată pe laptop, apoi acceptă fereastra care apare:
```
dotnet dev-certs https --trust
```
Fără el, browserul afișează „Not secure” pentru API.

### 4. Pornirea serverului (API + baza de date)
1. Pornește **Docker Desktop** și așteaptă „Engine running”.
2. Deschide în Visual Studio **`server/GreenLoot.slnx`** (File → Open → Project/Solution). Nu deschide folderul, ci fișierul `.slnx`.
3. Verifică: proiectul de start (scris îngroșat) este **docker-compose**, iar butonul de Run scrie **Docker Compose**.
4. Apasă **Run**:
   - pornesc containerele `db` (MySQL 8.4) și `greenloot.api`;
   - la prima pornire MySQL are nevoie de 20–30 de secunde;
   - API-ul aplică singur migrațiile (creează tabelele și datele fixe);
   - se deschide **Scalar**, pagina cu toate endpoint-urile API-ului.
5. Test: `https://localhost:7080/api/regiuni` trebuie să întoarcă cele 4 regiuni cu orașele lor.

| Adresă | Ce e |
|---|---|
| `https://localhost:7080/scalar/v1` | documentația API-ului (endpoint-uri, testare) |
| `https://localhost:7080/api/...` | API-ul |
| `localhost:3307` | MySQL (din DataGrip) |

### 5. Pornirea clientului (Angular)
Într-un terminal separat:
```
cd client
npm install          (doar prima dată și când se schimbă package.json)
npx ng serve --open
```
Aplicația se deschide pe `http://localhost:4200`. Apelurile la `/api` ajung la API prin `proxy.conf.json`.

**Important:** API-ul trebuie să ruleze în Visual Studio (Run sau **Ctrl+F5**) cât timp lucrezi în Angular. Dacă oprești aplicația din VS, containerul rămâne pornit, dar API-ul din el nu mai răspunde, iar `ng serve` afișează `http proxy error: /api/...`.

### Conturi demo
Create automat la prima pornire a API-ului (`Infrastructure/Persistence/DateDemo.cs`), doar în Development:

| Cont | Rol | Parolă |
|---|---|---|
| `voluntar@greenloot.test` | VOLUNTAR (Ana Popescu, București) | `Demo1234!` |
| `coordonator@greenloot.test` | COORDONATOR (Asociația Verde Urban) | `Demo1234!` |
| `coordonator2@greenloot.test` | COORDONATOR (Oltenia Curată) | `Demo1234!` |
| `coordonator3@greenloot.test` | COORDONATOR (Sibiu Verde) | `Demo1234!` |
| `admin@greenloot.test` | ADMIN | `Demo1234!` |
| `sistem@greenloot.test` | SISTEM (cont tehnic, fără login) | – |

Plus 3 instituții și 7 acțiuni: 6 APROBATE (în toate cele 4 regiuni, cu date relative la ziua pornirii, deci mereu în viitor) și 1 PROPUSĂ (pentru moderarea din Sprint 2). Pentru a le recrea de la zero: `docker compose down -v` în folderul `server`, apoi Run.

### Angular și API-ul
- `client/src/app/core/api/actiuni.service.ts` are comutatorul `FOLOSESTE_DATE_TEST`. Cât e `true`, W02 și W03 folosesc datele din `actiuni.mock.ts`; când endpoint-urile `/api/actiuni` sunt gata, se pune pe `false`
- regiunile și orașele din filtre vin deja din API-ul real (`GET /api/regiuni`)
- forma JSON-ului pentru acțiuni e fixată în `core/models/actiune.ts` (contractul dintre client și server)

### 6. Baza de date din DataGrip (opțional)
New → Data Source → **MySQL**:
| Câmp | Valoare |
|---|---|
| Host | `localhost` |
| Port | **3307** (nu 3306, ca să nu intre în conflict cu un MySQL instalat local) |
| User / Password | `greenloot` / `greenloot_dev` |
| Database | `greenloot` |

- dacă cere driverul, apasă **Download**;
- dacă apare „Public Key Retrieval is not allowed”: tab-ul **Advanced** → `allowPublicKeyRetrieval = true`;
- dacă nu apar tabelele: proprietățile conexiunii → tab-ul **Schemas** → bifează `greenloot`.

În Visual Studio, „SQL Server Object Explorer” **nu** arată baza noastră (e doar pentru SQL Server).

### Migrații (doar Alexia)
În Package Manager Console (Tools → NuGet Package Manager), pe un singur rând:
```
Add-Migration NumeMigratie -Project GreenLoot.Infrastructure -StartupProject GreenLoot.Api -OutputDir Persistence/Migrations
```
Migrațiile se aplică automat la următorul Run. După `git pull` cu o migrație nouă, e suficient un Run.

### Probleme frecvente
| Problemă | Rezolvare |
|---|---|
| `failed to connect to the docker API` / `dockerDesktopLinuxEngine` | Docker Desktop nu e pornit |
| Run nu pornește containerele | proiectul de start nu e docker-compose: click dreapta pe **docker-compose** → Set as Startup Project |
| Port ocupat (3307 sau 7080) | alt program folosește portul; oprește-l sau anunță echipa |
| „Not secure” în browser | `dotnet dev-certs https --trust`, apoi repornește browserul |
| Baza de date „stricată” / vrei să o iei de la zero | din folderul `server`: `docker compose down -v`, apoi Run (se recreează tot) |
| `Remove-Item` / `ls` nu merge | ești în **cmd**, nu în PowerShell; în cmd: `del`, `dir` |
| Visual Studio nu lasă să ștergi fișiere | închide Visual Studio înainte |
| `ng serve`: `http proxy error: /api/regiuni` / `socket disconnected before secure TLS connection` | API-ul nu rulează: pornește-l din Visual Studio (Ctrl+F5) și verifică `https://localhost:7080/api/regiuni` |
| Modificările nu apar în browser | Ctrl+Shift+R (reîncărcare fără cache); la fișiere descărcate de mai multe ori, verifică să folosești varianta cea mai nouă (`nume (1).zip`) |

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
| Insigne | abțibilduri pe containerul SGR, în loc de elemente în copac | varianta B; condițiile insignelor (3.5.6) rămân aceleași |
| Acces la date din Application | interfața `IGreenLootDbContext`, implementată de `GreenLootDbContext` | Application nu depinde de Infrastructure (Clean Architecture, raport 7) |
| Filtrele din W02 | păstrate în URL (`/?regiune=1&de=...`) | tactica (a) din 3.3: un link filtrat se poate trimite mai departe |
| `aprobat_de` | cheie străină simplă spre utilizator, fără verificarea rolului ADMIN în baza de date | se verifică în aplicație |

## Echipa și responsabilitățile în Sprint 1

| Cine | Ce face |
|---|---|
| **Alexia** | baza de date și migrațiile, datele demo, structura aplicației Angular, W02, W03, „Containerul meu” |
| **Cezar** | A1 – înregistrare, login cu JWT, protecție pe roluri (server și client), W01 |
| **Daria** | A2 + A3 – endpoint-urile pentru acțiuni, înscriere și retragere (server și client), W06 |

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
   git commit -m "Adaugă pagina cu lista de acțiuni"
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
- [x] Structura aplicației Angular: meniu responsive, rute, layout cu Angular Material
- [x] `proxy.conf.json`: `/api` → `https://localhost:7080`
- [x] Repo GitHub privat, `.gitignore`, protecție pe `main` (PR + 1 aprobare)
- [x] Proiect ASP.NET Core Web API pe .NET 10, cu cele 4 straturi din raport
- [x] Proiect Angular cu Angular Material
- [x] API rulat în Docker, pe https
- [x] Docker Compose: API + MySQL pornesc împreună din Visual Studio (porturi fixe: 7080 https, 3307 MySQL)
- [x] Colegii adăugați ca colaboratori
- [ ] Proiectul pornit pe toate laptopurile
- [ ] Board de sarcini (GitHub Projects)

### Baza de date (P1, P2)
- [x] Entitățile pentru Sprint 1–2: regiune, oraș, instituție, utilizator, profil voluntar / coordonator, material, acțiune, acțiune–material, înscriere
- [x] Constrângeri CHECK, chei compuse pentru roluri, indecși din raport (6.6)
- [x] Date fixe: 4 regiuni, 9 orașe, 5 materiale
- [x] Prima migrație aplicată în MySQL; `GET /api/regiuni` întoarce regiunile și orașele din baza de date
- [ ] Populația regiunilor (pentru clasamentele per capita)
- [x] Date demo: conturi pentru fiecare rol, 3 instituții, 7 acțiuni
- [x] Interfața `IGreenLootDbContext` pentru serviciile din Application

### Învățare (L1)
- [ ] Familiarizare cu Scrum (roluri, ceremonii, backlog)
- [x] Exemplu simplu client–API: filtrele din W02 cer `/api/regiuni` prin proxy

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
- [x] Ecranele W02 (listă, cu filtre în URL și paginare) și W03 (detalii, „Copiază linkul”) în Angular, responsive, pe date de test

### A3. Înscriere și retragere (I2, P3)
- [ ] `POST` / `DELETE /api/actiuni/{id}/inscrieri`
- [ ] Reguli pe server: acțiune APROBATĂ și neîncepută, locuri libere (fără depășire la înscrieri simultane), fără suprapunere cu alte înscrieri
- [ ] Ecranul W06 „Acțiunile mele”
- [x] Containerul SGR în etapa 1 pe „Containerul meu” (W04)

### Verificare (T1, C1)
- [ ] Teste manuale în browser: operațiile uzuale reușesc; datele lipsă și accesul nepermis sunt semnalate
- [ ] Demo: autentificare → găsirea unei acțiuni → înscriere
- [ ] Review și retrospectivă cu Scrum Masterii
