# GreenLoot

Aplicație web de voluntariat pentru acțiuni de ecologizare, cu componentă de gamification.
Proiect pentru cursul **Ingineria programării**, echipa 30: Moroianu Alexia, Răduț Daria, Tănase Cezar.

Volunteering platform for clean-up actions with a gamification layer: volunteers enrol in
actions, collect recyclable materials and earn experience points, levels, badges and boosts;
coordinators organise the actions and validate participations; administrators moderate.

| Component | Technology | Folder |
|---|---|---|
| Client | Angular 22 + Angular Material | `client/` |
| Server | ASP.NET Core Web API (.NET 10), Clean Architecture | `server/` |
| Database | MySQL 8.4 (Pomelo + EF Core 9) | `server/docker-compose.yml` |
| Packaging | Docker: all-in-one image, multi-service compose, hardened nginx | `deploy/` |

## Quick start (Docker)

The fastest way to see the application: one container with the database, the API and the web front end.

```bash
docker build -f deploy/Dockerfile -t greenloot .
docker run -d --name greenloot -p 8080:8080 greenloot
docker logs -f greenloot       # wait for "web front end listening on port 8080"
```

Open <http://localhost:8080>. The first start initialises the database and takes about a minute.

The image ships no password. The database credentials, the JWT signing key and the password of
the demo accounts are generated at the first start and kept inside the data directory; they are
never written to the log:

```bash
docker exec greenloot cat /var/lib/mysql/greenloot-secrets.env
```

To choose the demo password yourself add `-e Demo__Parola='...'`; to start without demo data add
`-e Demo__Seed=false`. Images, compose, configuration and verification: [deploy/README.md](deploy/README.md).

## Documentation

| Document | Content |
|---|---|
| [docs/configuration.md](docs/configuration.md) | every setting the application reads, with its default |
| [docs/testing.md](docs/testing.md) | unit tests, API scenario suites, deployment smoke test, continuous integration |
| [docs/security.md](docs/security.md) | the finding register: what was found, what was fixed, how it was verified |
| [SECURITY.md](SECURITY.md) | how to report a vulnerability; what a safe deployment looks like |
| [deploy/README.md](deploy/README.md) | images, compose, constrained networks, smoke test |
| [CHANGELOG.md](CHANGELOG.md) | notable changes |
| [docs/sprint-history.md](docs/sprint-history.md) | the sprint journals (Romanian) |
| The sections below | screenshots, architecture, local development, decisions, team, Git workflow (Romanian) |

---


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
    api/                     serviciile care apelează API-ul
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

### 4. Secretele locale (o singură dată pe laptop)
Cheia de semnare a token-urilor și parola conturilor demo **nu mai sunt în repo**. API-ul refuză să pornească fără ele. Păstrează-le în user secrets; Visual Studio le montează în container la Run.
```
dotnet user-secrets set "Jwt:Cheie" "<cheie aleatorie de cel puțin 64 de caractere>" --project server/GreenLoot.Api
dotnet user-secrets set "Demo:Parola" "<parola conturilor demo>" --project server/GreenLoot.Api
```
O cheie bună: `node -e "console.log(require('crypto').randomBytes(48).toString('base64'))"` (64 de caractere). Verificare: `dotnet user-secrets list --project server/GreenLoot.Api` arată cele două chei. Detalii în [docs/configuration.md](docs/configuration.md).

### 5. Pornirea serverului (API + baza de date)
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

### 6. Pornirea clientului (Angular)
Într-un terminal separat:
```
cd client
npm install          (doar prima dată și când se schimbă package.json)
npx ng serve --open
```
Aplicația se deschide pe `http://localhost:4200`. Apelurile la `/api` ajung la API prin `proxy.conf.json`.

**Important:** API-ul trebuie să ruleze în Visual Studio (Run sau **Ctrl+F5**) cât timp lucrezi în Angular. Dacă oprești aplicația din VS, containerul rămâne pornit, dar API-ul din el nu mai răspunde, iar `ng serve` afișează `http proxy error: /api/...`.

### Conturi demo
Create automat la prima pornire a API-ului, doar în Development. **Nu au o parolă prestabilită**: folosesc parola din `Demo:Parola` (pasul 4); fără ea prima pornire se oprește și arată comanda de setat.

| Cont | Rol |
|---|---|
| `admin@greenloot.test` | ADMIN |
| `coordonator@greenloot.test` | COORDONATOR – Mihai Ionescu (Asociația Verde Urban, București) |
| `coordonator2@greenloot.test` | COORDONATOR – Elena Dumitrescu (Oltenia Curată, Craiova) |
| `coordonator3@greenloot.test` | COORDONATOR – Andrei Stan (Sibiu Verde, Sibiu) |
| `voluntar@greenloot.test` | VOLUNTAR – Ana Popescu (București): 202 XP, 20 de sticle, nivelul 2 |
| `voluntar2@greenloot.test` … `voluntar9@greenloot.test` | VOLUNTAR – Radu, Maria, Vlad, Irina, Paul, Sorina, Dan, Bianca |
| `coordonator.nou@greenloot.test` | COORDINATOR – Ioana Marin, cu cererea de coordonator în așteptare |
| `sistem@greenloot.test` | SISTEM (cont tehnic, fără parolă; nu se poate autentifica) |

Plus 3 instituții și acțiunile din scenariile de demo (două în desfășurare, de validat; altele aprobate, în viitor; una propusă), cu date relative la ziua primei porniri. Numerele de start sunt cele din documentul de scenarii: Ana 202 XP, Mihai „Nou” (50), Andrei „Păzitor al pădurii” (88).

Pentru a le recrea de la zero: `docker compose down -v` în folderul `server`, apoi Run. O bază de date creată înainte de realinierea datelor demo (16 decembrie 2026) păstrează rândurile vechi: registrul de puncte nu poate fi rescris, deci recrează volumul ca să vezi datele noi.

### Angular și API-ul
- clientul ia toate datele din API (nu mai există comutator pe date de test); forma JSON-ului pentru acțiuni e fixată în `core/models/actiune.ts` (contractul dintre client și server)
- regiunile și orașele din filtre vin de la `GET /api/regiuni`

### 7. Baza de date din DataGrip (opțional)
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
| API-ul nu pornește: `Jwt:Cheie` | nu ai cheia în user secrets: vezi pasul 4 |
| API-ul nu pornează: `Demo:Parola` | nu ai parola conturilor demo în user secrets: vezi pasul 4 |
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
| Parola conturilor demo | fără valoare prestabilită: `Demo:Parola` e obligatorie când se creează datele demo | o parolă scrisă în repository deschide orice instalare lăsată cu setările implicite |
| Cheia de semnare a token-urilor | `Jwt:Cheie` e obligatorie (cel puțin 64 de caractere); start-ul e refuzat și cu cheia care a fost cândva în repository | o cheie publică lasă pe oricine să semneze token-uri |
| Datele demo | realiniate cu documentul de scenarii (Ana 202 XP și 20 de sticle, Mihai „Nou”, Andrei „Păzitor al pădurii”) | demo-ul se reproduce cu numerele din document |
| Reguli dublate în baza de date | trigger-ele și vizorea `v_scor_coordonator` rămân pe lângă verificările din aplicație | logica stă în `GreenLoot.Application` (raport 7); trigger-ele sunt a doua barieră (registrul de puncte nu se modifică, o înscriere primește puncte de un fel o singură dată) și citesc aceiași parametri din `parametru_gamificare` |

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

## Istoricul sprinturilor

Jurnalele sprinturilor (plan, împărțirea task-urilor, ce s-a făcut și ce a rămas) sunt în [docs/sprint-history.md](docs/sprint-history.md).
