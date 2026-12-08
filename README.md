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
- [x] Înregistrare (nume, e-mail, parolă, oraș, consimțământ GDPR) și login cu token
- [x] Rol pe cont (VOLUNTAR / COORDONATOR / ADMIN), cu profilul corespunzător creat automat
- [x] Endpoint-uri protejate pe roluri
- [x] Ecranul W01 în Angular și gărzile de rută pe roluri

### A2. Găsirea acțiunilor (I2)
- [x] `GET /api/actiuni` cu filtre (regiune / oraș, perioadă) și paginare
- [x] `GET /api/actiuni/{slug}`: pagina acțiunii, accesibilă și fără cont
- [x] Ecranele W02 (listă, cu filtre în URL și paginare) și W03 (detalii, „Copiază linkul”) în Angular, responsive, pe date de test

### A3. Înscriere și retragere (I2, P3)
- [x] `POST` / `DELETE /api/actiuni/{id}/inscrieri`
- [x] Reguli pe server: acțiune APROBATĂ și neîncepută, locuri libere (fără depășire la înscrieri simultane), fără suprapunere cu alte înscrieri
- [x] Ecranul W06 „Acțiunile mele”
- [x] Containerul SGR în etapa 1 pe „Containerul meu” (W04)

### Verificare (T1, C1)
- [x] Teste manuale în browser: operațiile uzuale reușesc; datele lipsă și accesul nepermis sunt semnalate
- [x] Demo: autentificare → găsirea unei acțiuni → înscriere
- [ ] Review și retrospectivă cu Scrum Masterii



## Sprint 2 (28 noiembrie – 7 decembrie)

**Scop:** fluxul complet al unei acțiuni, după diagrama de stări din raportul de proiectare (8.4): coordonatorul o propune, adminul o aprobă sau o respinge, voluntarii se înscriu, acțiunea se termină, coordonatorul validează participarea, iar voluntarii primesc XP și văd sticlele în containerul SGR.

**În afara Sprintului 2, după rapoarte:** lista de utilizatori (CF-A03, Sprint 3) și harta (A8, Sprint 4).

| Cine | Ce face |
|---|---|
| **Daria** | propunere și modificare (W08), validare (W09), statusurile noi în Acțiunile mele (W06) |
| **Cezar** | cererea de cont de coordonator (CF-C01), moderare (W10), panoul coordonatorului (W07), anularea acțiunii, jobul programat pentru statusuri |
| **Alexia** | migrații și date demo, XP și nivel pe server, containerul SGR cu fizică (W04), review-uri pe server |
| **Primul care termină** | insignele |

### Ciclul de viață al acțiunii (raport, Figura 19)
- `PROPUSA` → `APROBATA`: adminul aprobă
- `PROPUSA` → `RESPINSA`: adminul respinge, cu motiv
- `RESPINSA` → `PROPUSA`: coordonatorul modifică și retrimite
- `APROBATA` → `APROBATA`: coordonatorul modifică, fără reaprobare
- `APROBATA` → `ANULATA`: coordonatorul anulează, înainte de început
- `APROBATA` → `DESFASURATA`: jobul, după ora de sfârșit
- `DESFASURATA` → `VALIDATA`: coordonatorul validează, în cel mult 7 zile
- `DESFASURATA` → `NEVALIDATA`: jobul, după 7 zile fără validare
- `NEVALIDATA` → `VALIDATA`: adminul validează în locul coordonatorului

Orice altă trecere de stare e refuzată de server (raport, 6.4: tranzițiile sunt verificate de aplicație).

### De decis
- [ ] **Harta la prezentarea din 16 decembrie:** în rapoarte e în Sprint 4, după prezentare, dar planul trimis profesorului o include. Ori o aducem în Sprint 3, ori o scoatem din demo și îi spunem profesorului.
- [ ] **Validarea prin procedura stocată:** raportul (6.4) cere `valideaza_actiune`, apelată din aplicație în aceeași tranzacție cu punctele. Varianta propusă: Alexia face procedura printr-o migrare, Daria o apelează din serviciu. Dacă rămânem la validarea scrisă doar în C#, o trecem la abateri în raport.
- [ ] **Modificarea și anularea (CF-C03):** în raportul de proiectare sunt în iterația 3. Rămân în Sprint 2 doar dacă și planul mentorilor le pune aici.

### Ziua 1 – de stabilit împreună
- [x] **Datele demo** (Alexia): o acțiune încheiată cu voluntari înscriși, una `PROPUSA`, o cerere de coordonator în așteptare și acțiuni pentru testarea jobului (vezi mai jos).
- [ ] **Rutele din client**, ca linkurile din W07 să poată fi puse fără să se aștepte codul celorlalți: `/coordonator/actiune/noua` (W08), `/coordonator/actiune/:id/modifica` (W08), `/coordonator/validare/:id` (W09), `/admin/moderare` (W10)
- [x] **Interfața pentru XP:** `IGamificareService.AplicaValidareAsync(actiuneId)`. Alexia o scrie, Daria o apelează din validare. E înregistrată cu o implementare goală, deci Daria o apelează direct, fără `TODO`; validarea merge fără puncte până e gata calculul.
- [x] **Câmpurile noi** din baza de date: `jurnal_audit` (motivele de respingere merg în `detalii`), `cantitate`, `anulata_la` și `motiv_anulare` pe acțiune. Cererea de coordonator folosește `profil_coordonator.status_cerere`, care exista deja. Alte câmpuri le cereți Alexiei, ea face migrarea.
- [ ] **Formele de JSON** trecute în modelele din `client/src/app/core/models`

### Ce e deja în baza de date (migrarea `Sprint2_Moderare_Anulare_Validare`)
- `actiune.anulata_la`, `actiune.motiv_anulare` (`METEO` / `FORTA_MAJORA` / `ALTUL`). CHECK: toate trei (`ANULATA`, data, motivul) se setează odată, altfel baza refuză.
- `cantitate (actiune_id, material_id, kg)`, unic pe pereche, `kg >= 0`
- `jurnal_audit (actor_id, operatie, entitate, entitate_id, detalii, la)`, doar de adăugare: triggerele refuză `UPDATE` și `DELETE`
- trigger: o acțiune nu trece în `VALIDATA` cât timp are înscrieri `INSCRIS` sau `PREZENT_NEVALIDAT`
- jurnalul se scrie cu `db.Jurnalizeaza(actorId, OperatiiAudit.X, EntitatiAudit.Y, id, new { motiv })`, în **același** `SaveChanges` cu decizia; denumirile operațiilor sunt în `OperatiiAudit`

**Conturi demo noi** (parola `Demo1234!`): `coordonator.nou@greenloot.test` (cerere `IN_ASTEPTARE`), `voluntar2@greenloot.test`, `voluntar3@greenloot.test`.

**Acțiuni demo noi:**

| Acțiune | Status | Pentru |
|---|---|---|
| Ecologizare în Parcul Herăstrău | `DESFASURATA`, 3 voluntari înscriși | validare (Daria) |
| Curățenie pe Valea Cascadelor | `APROBATA`, terminată ieri | jobul → `DESFASURATA` (Cezar) |
| Colectare selectivă în Titan | `DESFASURATA` de 9 zile | jobul → `NEVALIDATA`, apoi validarea de către admin |
| acțiunea propusă din Sprint 1 | `PROPUSA` | moderare (Cezar) |

---

### Daria – propune și validează

**W08 – Propune / modifică acțiune (CF-C02, CF-C03)**
- [x] `POST /api/actiuni` – acțiunea se creează cu status `PROPUSA`, doar de un coordonator **aprobat** (`status_cerere = APROBAT`)
- [x] `PUT /api/actiuni/{id}` – modificare doar de coordonatorul ei, după status:
  - `PROPUSA` → rămâne `PROPUSA`
  - `RESPINSA` → redevine `PROPUSA` (retrimisă la moderare)
  - `APROBATA` → rămâne `APROBATA`, fără reaprobare (notificarea înscrișilor vine în Sprint 3, cu notificările)
  - în orice alt status → eroare
- [x] La o acțiune `RESPINSA`, formularul afișează motivul respingerii (ultima intrare `RESPINGERE_ACTIUNE` din `jurnal_audit` pentru acțiunea respectivă)
- [x] Validări pe server: date în viitor, sfârșit după început, locuri > 0, oraș existent, cel puțin un material
- [x] Slug-ul se generează automat din titlu și oraș
- [x] Formularul Angular: titlu, oraș, dată, durată, locuri, materiale, echipament, ținută, instrucțiuni, punct de întâlnire
- [x] Erorile de la server apar sub câmpuri

**W09 – Validare (CF-C06, CF-C07)**
- [x] `GET /api/actiuni/{id}/inscrieri` – lista înscrișilor, pentru coordonatorul acțiunii (accesul adminului la acțiunile `NEVALIDATA`: Sprint 3)
- [x] `POST /api/actiuni/{id}/validare` – prezent/absent, ore, cantități pe material
- [x] Validarea doar de coordonatorul acțiunii, cât e `DESFASURATA` (validarea de către admin: Sprint 3)
- [x] Fiecare înscriere primește o decizie: `VALIDAT` (cu ore > 0 și cel mult durata acțiunii) sau `ABSENT`
- [x] Cantitățile doar pentru materialele acțiunii, `kg >= 0`
- [x] Totul într-o singură tranzacție, în ordinea: înscrieri + cantități → `SaveChanges` → `AplicaValidareAsync` → acțiunea în `VALIDATA` + `ValidataLa` + jurnal (`ValidareActiune`) → `SaveChanges` → `Commit`. Două `SaveChanges`: dacă acțiunea trece în `VALIDATA` înaintea înscrierilor, triggerul refuză validarea.
- [x] Ecranul Angular: listă cu bifă „prezent”, ore, cantități, buton „Validează și publică”

**W06 – Statusurile noi**
- [x] „În așteptarea validării” = înscriere `INSCRIS` la o acțiune `DESFASURATA` sau `NEVALIDATA`
- [x] „Validat” și „Absent”, după statusul înscrierii
- [x] „Anulată”, dacă acțiunea e `ANULATA`
- [x] Statusul vine de la server, nu se calculează în client

**Teste**
- [x] Un voluntar nu poate propune sau modifica acțiuni (403)
- [x] Un coordonator în așteptare sau respins nu poate propune acțiuni
- [x] Un coordonator nu poate modifica sau valida acțiunea altui coordonator (403)
- [x] O acțiune `RESPINSA` modificată redevine `PROPUSA`
- [x] O acțiune `DESFASURATA`, `VALIDATA` sau `ANULATA` nu mai poate fi modificată
- [x] Validarea unei acțiunii care nu e `DESFASURATA` dă eroare
- [x] Ore peste durata acțiunii dau eroare
- [x] Validarea a doua oară dă eroare, fără XP dublu
- [x] Dacă validarea pică la jumătate, nu rămâne nimic salvat (tranzacția se anulează)

---

### Cezar – acces și administrare

**CF-C01 – Cerere de cont de coordonator**
- [x] Butonul „Solicită cont de coordonator” în W01 deschide un formular separat de înregistrare ca coordonator: datele contului + instituția, aleasă din listă
- [x] `GET /api/institutii` – lista instituțiilor, publică, pentru formular
- [x] Înregistrarea creează, într-o singură tranzacție, contul cu rolul `COORDONATOR` și `ProfilCoordonator` cu `status_cerere = IN_ASTEPTARE`
- [x] Un cont are un singur rol: un voluntar nu devine coordonator, ci își face un cont separat (email diferit)
- [x] Login: un coordonator `IN_ASTEPTARE` sau `RESPINS` e refuzat cu mesaj („Cererea ta e în așteptare” / „Cererea ta a fost respinsă: motiv”). Se adaugă `ContInAsteptare` și `ContRespins` în `EroareAuth`, ca `ContSuspendat`, verificate în `ConturiService.VerificaCredentialeleAsync`.
- [x] Făcut din rândul de mai sus: login refuzat cu 403 pentru `IN_ASTEPTARE` și `RESPINS`, cu mesaj separat; valorile sunt `CerereInAsteptare` și `CerereRespinsa` în `EroareAuth`, verificate în `AuthService.AutentificaAsync`. Rămâne: motivul respingerii în mesaj
- [x] Formularul are ruta `/cerere-coordonator`, iar parola are aceleași reguli ca la contul nou
- [x] Nu se poate trimite o a doua cerere cât timp prima e `IN_ASTEPTARE` (409)
- [x] După respingere, cererea se poate trimite din nou cu același e-mail și aceeași parolă; cu altă parolă dă 409
- [x] Motivul respingerii apare în mesajul de login („…a fost respinsă. Motiv: … Poți trimite o cerere nouă.”), luat din ultima intrare `RESPINGERE_COORDONATOR` din jurnal
- [x] Retrimiterea se scrie în jurnal (`RETRIMITERE_COORDONATOR`, autorul e solicitantul)
- [x] Cu e-mailul și parola unui cont de voluntar, răspunsul (409) explică faptul că un cont are un singur rol și cere alt e-mail; cu altă parolă rămâne mesajul general, ca rolul unui cont să nu poată fi aflat de altcineva
- [x] În formular, sub e-mail: „Ai deja cont de voluntar? Folosește alt e-mail: un cont are un singur rol.”; după trimitere, un mesaj provizoriu spune că răspunsul se află la autentificare (anunțul pe e-mail: Draft Sprint 3)

**W10 – Moderare (CF-A01, CF-A02)**
- [x] Tab-ul „Cereri coordonator”: listare, aprobare (`status_cerere = APROBAT`, `aprobat_de_id` = adminul), respingere cu motiv (`RESPINS`)
- [x] Tab-ul „Acțiuni propuse”: listare, previzualizare, aprobare (`APROBATA`), respingere cu motiv (`RESPINSA`)
- [x] Tab-ul „Acțiuni nevalidate”: acțiunile `NEVALIDATA`, doar listă (linkul spre validare ca admin: Sprint 3)
- [x] Se decide doar asupra unei cereri `IN_ASTEPTARE` și a unei acțiuni `PROPUSA`
- [x] O acțiune aprobată apare în lista publică, una respinsă nu
- [x] Fiecare decizie se scrie în jurnalul de audit, în același `SaveChanges` (motivul în `detalii`)
- [x] Endpoint-uri sub `/api/admin/...`; ruta protejată cu `rolGuard('ADMIN')` și link în meniu
- [x] Rutele: `GET /api/admin/cereri-coordonator`, `GET /api/admin/actiuni-propuse`, `GET /api/admin/actiuni-nevalidate`, `POST /api/admin/cereri-coordonator/{utilizatorId}/aprobare` și `/respingere`, `POST /api/admin/actiuni/{id}/aprobare` și `/respingere`
- [x] Motivul respingerii e obligatoriu, cel mult 500 de caractere
- [x] O acțiune care a început deja nu mai poate fi aprobată (409)
- [x] Rândul cererii sau al acțiunii e blocat (`FOR UPDATE`) cât timp se decide, ca două decizii simultane să nu treacă amândouă
- [x] Data cererii (raport, Figura 10) e data ultimei retrimiteri din jurnal sau, dacă nu există, data contului

**W07 – Panoul coordonatorului (CF-C03, CF-C04)**
- [x] `GET /api/coordonator/actiuni` – doar acțiunile coordonatorului logat, cu status și număr de înscriși
- [x] Butoane după status:
  - `PROPUSA` → Modifică
  - `RESPINSA` → motivul respingerii + Modifică și retrimite
  - `APROBATA` → Modifică, Anulează
  - `DESFASURATA` → Validează
  - `NEVALIDATA` → mesaj „Termenul de validare a trecut; acțiunea o validează administratorul”
  - `VALIDATA`, `ANULATA` → doar vizualizare
- [x] Ruta protejată cu `rolGuard('COORDONATOR')` și link în meniu
- [x] Pagina e `/coordonator` („Panoul meu”), cu acțiunile împărțite în Active și Încheiate (`NEVALIDATA`, `VALIDATA`, `ANULATA`) și butonul „Acțiune nouă”
- [x] Butoanele permise vin de la server (`poateModifica`, `poateAnula`, `poateValida`); „Număr de înscriși” = înscrierile care nu sunt `RETRAS` sau `ANULAT`
- [x] Linkurile duc la rutele stabilite în Ziua 1 (`/coordonator/actiune/noua`, `/coordonator/actiune/:id/modifica`, `/coordonator/validare/:id`); până există paginile Dariei, ele trimit la pagina principală
- [x] După login, coordonatorul ajunge în W07, iar adminul în W10 (raport, Figura 11); un `returnUrl` are în continuare prioritate

**Anularea acțiunii (CF-C03)**
- [x] `POST /api/actiuni/{id}/anulare` – doar de coordonatorul ei, doar din `APROBATA` și doar înainte să înceapă
- [x] Motivul e obligatoriu: `METEO`, `FORTA_MAJORA` sau `ALTUL`; se setează odată `ANULATA`, `AnulataLa` și `MotivAnulare`, plus jurnal (`AnulareActiune`)
- [x] Acțiunea anulată dispare din lista publică, iar voluntarii înscriși o văd ca anulată în Acțiunile mele
- [x] Butonul din W07, cu confirmare și alegerea motivului
- [x] Înscrierile rămân `INSCRIS`; în „Acțiunile mele” acțiunea apare ca „Acțiune anulată”, fără butonul de retragere
- [x] Controller separat (`AnulariController`), cu rândul acțiunii blocat (`FOR UPDATE`) cât timp se anulează; în jurnal se păstrează și orele rămase până la început (`oreInainte`), pentru regula anulării târzii (raport, E12 și E13)

**Jobul programat**
- [x] `BackgroundService` care rulează periodic (de exemplu la 5 minute)
- [x] `APROBATA` → `DESFASURATA` după ora de sfârșit
- [x] `DESFASURATA` → `NEVALIDATA` după 7 zile fără validare (apare în tab-ul „Acțiuni nevalidate” din W10)
- [x] Fiecare trecere se scrie în jurnal cu contul `SISTEM` (`ActiuneDesfasurata`, `ActiuneNevalidata`)
- [x] Nu atinge acțiunile anulate sau deja validate
- [x] Rulează o dată la pornirea serverului, apoi la intervalul din `appsettings.json` (`Joburi:IntervalMinute`, implicit 5)

**Teste**
- [x] Un voluntar sau coordonator nu poate accesa moderarea (403)
- [x] Doar o acțiune `PROPUSA` și o cerere `IN_ASTEPTARE` pot fi aprobate sau respinse; a doua decizie dă eroare
- [x] O acțiune respinsă, modificată și retrimisă poate fi aprobată (partea de aprobare e gata; se testează ulterior si dupa `PUT /api/actiuni/{id}`; din cerintele Dariei)
- [x] Un coordonator `IN_ASTEPTARE` sau `RESPINS` nu se poate autentifica
- [x] Un coordonator nu poate anula acțiunea altui coordonator (403)
- [x] O acțiune care a început, sau care nu e `APROBATA`, nu poate fi anulată
- [x] Anularea fără motiv dă eroare
- [x] Jobul schimbă corect statusurile (acțiunile demo „Valea Cascadelor” și „Titan”)
- [x] Cererea de coordonator testată manual: trimitere, a doua cerere, e-mail folosit, login blocat, aprobare și respingere
- [x] `tests/sp2-moderare.mjs`: teste automate pentru cererea de coordonator și moderare. Se rulează din `tests` cu `node sp2-moderare.mjs`, cu serverul pornit. Aprobă acțiunea `PROPUSA` din datele demo, deci după rulare se resetează baza de date dacă e nevoie
- [x] `tests/sp2-panou-coordonator.mjs`: teste automate pentru W07, anulare și completările de la cererea de coordonator. Se rulează la fel (`node sp2-panou-coordonator.mjs`). Ambele scripturi folosesc datele demo (acțiunea `PROPUSA`, acțiunile lui `coordonator@`), deci fiecare se rulează pe o bază resetată
- Pentru testul „acțiune începută”, înainte de script, în MySQL: `UPDATE actiune SET inceput = UTC_TIMESTAMP() - INTERVAL 1 HOUR, sfarsit = UTC_TIMESTAMP() + INTERVAL 2 HOUR WHERE slug LIKE 'colectare-sticla-ploiesti-%';` (altfel testul apare ca SKIP)
- [x] Panoul, anularea și „Acțiune anulată” la voluntar verificate și manual în browser

**Altele**
- [x] În Edge se ascunde butonul propriu al browserului pentru afișarea parolei, ca să rămână doar al nostru (`styles.scss`)

---
### Alexia – bază de date, XP și containerul SGR

**Bază de date și date demo**
- [x] Migrarea pentru Sprint 2: `jurnal_audit`, `cantitate`, anularea pe acțiune, triggerele
- [x] Datele demo pentru Sprint 2 (vezi mai sus)
- [x] Migrarea pentru gamificare: `tranzactie_puncte` (doar de adăugare, triggere), `nivel`, `parametru_gamificare`
- [x] Un voluntar cu câteva participări validate: Ana are 2 participări (202 XP, nivelul 2, 20 de sticle), exemplul din raport (3.5.11) fără boost și feedback
- [ ] Procedura `valideaza_actiune` și triggerele rămase din raport (6.4), dacă se decide varianta cu procedura
- [ ] Migrațiile cerute de Daria și Cezar (până acum nu a fost nevoie de altele)

**XP și nivel (server)**
- [x] `IGamificareService` cu `AplicaValidareAsync(actiuneId)` – algoritmul din raport (3.5.4), forma simplă: bază + ore, seria lunară, Primul pas, Explorator, Impact, plafonul zilnic, Frunze. Boost-ul, echipele și fotografiile vin în Sprint 3.
- [x] XP-ul se scrie în registrul de puncte, iar nivelul se calculează din pragurile din tabela `nivel`
- [x] Un voluntar absent nu primește XP
- [x] `GET /api/eu/progres` – forma din `ProgresVoluntar` (client), doar pentru VOLUNTAR

**Containerul SGR (W04)**
- [x] Fizica sticlelor cu matter.js: cad, se ciocnesc, se adună în container
- [x] Numărul de sticle vine din `/api/eu/progres` (o sticlă = o Frunză, ⌊XP / 10⌋ pe participare)
- [x] O sticlă nouă cade când voluntarul a primit XP de la ultima vizită (browserul ține minte sticlele văzute)
- [x] Merge și pe telefon, fără să încetinească pagina: animația se oprește când sticlele stau
- [ ] Golirea containerului când se umple trece în Sprint 3

**Review**
- [x] PR-ul de server al lui Cezar (cerere de coordonator, moderare, job)
- [x] PR-urile de server ale Dariei

**Teste**
- [x] `GET /api/eu/progres` fără login dă 401, ca coordonator 403
- [x] Un voluntar vede doar progresul lui (id-ul vine doar din token)
- [x] XP-ul și nivelul se potrivesc cu exemplele de calcul din raport (`tests/sp2-progres.mjs`)
- [x] Jurnalul de audit și registrul de puncte nu pot fi modificate sau șterse (triggere)

> Animația se poate revedea din consola browserului: `localStorage.removeItem('greenloot.sticleVazute.Ana')`, apoi refresh.
> După `git pull`: `npm install` în `client` (dependența nouă `matter-js`).
---




### Final de sprint (6–7 decembrie)
- [x] Toate PR-urile mergeuite în `main`
- [x] `tests/api-smoke.mjs` extins cu testele noi (inclusiv cele de 403) și trecut fără erori
- [x] Fluxul complet testat cu conturile demo: cerere de coordonator → aprobare → propunere → aprobare → înscriere → acțiunea se termină → validare → XP → sticlă nouă în container
- [x] Testat fluxul de respingere: propunere → respingere cu motiv → modificare → retrimitere → aprobare
- [x] Testat fluxul de anulare
- [x] Testat fluxul acțiunii nevalidate: 7 zile fără validare → `NEVALIDATA` → apare în tab-ul din W10
- [x] Nicio eroare în consola browserului sau a serverului pe parcursul testelor
- [x] README actualizat cu ce s-a adăugat

## Draft Sprint 3 (8–17 decembrie)

Ciornă, ca să nu se piardă ce a rămas din Sprintul 2. Se completează și se împarte la planificarea Sprintului 3.

**Mutate deja din Sprintul 2 (vezi mai sus)**
- [ ] Lista de utilizatori (CF-A03)
- [ ] Golirea containerului SGR când se umple

**De discutat la planificare**
- [ ] Adminul poate valida o acțiune `NEVALIDATA` (raport, 8.4 și E11): buton în tab-ul „Acțiuni nevalidate” din W10, spre ecranul de validare (W09), care trebuie să-l accepte și pe admin. Se poate face împreună cu reamintirea către coordonator înainte de termenul de 7 zile.
- [ ] E-mail către solicitant la decizia asupra cererii de coordonator: anunțul aprobării, respectiv respingerea cu motivul. Cât timp cererea nu e aprobată, contul nu se poate autentifica, deci e-mailul e singurul mod prin care solicitantul află rezultatul fără să încerce login-ul. Se face odată cu notificările pe e-mail din raport (CF-V10, CF-C08): o interfață de e-mail în Application, implementarea în Infrastructure și un server de e-mail de test în Docker (de exemplu Mailpit), ca e-mailurile să poată fi verificate fără să plece în realitate.
- [ ] După ce există e-mailul: mesajul afișat după trimiterea cererii de coordonator anunță că rezultatul vine pe e-mail (înlocuiește mesajul provizoriu din Sprint 2).




## Sprint 3 (8–15 decembrie)

**Scop:** tot ce se arată la review-ul EPIC 1 din 16 decembrie: harta, insignele, clasamentul, butoiul pe regiune, boost-ul, feedback-ul, scorul și rangurile coordonatorului, istoricul și notificările. Orice funcție arătată trebuie să fie completă, nu parțială.

**În afara Sprintului 3, pentru ianuarie:** check-in-ul cu QR (A8), suspendarea și ștergerea contului, Echipele Verzi.

| Cine | Ce face |
|---|---|
| **Alexia** | migrarea și datele demo, insignele pe server, boost-ul în calculul XP, golirea containerului SGR, demo-ul cu Docker Compose (cu Mailpit), review-uri pe server |
| **Daria** | adminul validează o acțiune `NEVALIDATA`, butonul de recunoaștere în W09, feedback-ul, istoricul, notificările în aplicație și pe e-mail |
| **Cezar** | harta, cu butoiul pe regiune, clasamentul, scorul și rangurile coordonatorului |
| **Primul care termină** | lista de utilizatori (CF-A03) |

**Ordinea:**
- 8–9 decembrie: Alexia face migrarea și datele demo. Ceilalți își încep între timp ecranele, cu date de test.
- Până pe 13 decembrie: fiecare își termină partea și deschide PR-urile.
- 14–15 decembrie: integrare, testarea scenariului de demo cap-coadă și corecturi. Nu mai intră nimic nou.

---

### Alexia

**Migrarea și datele demo**
- [ ] Coordonatele acțiunilor (latitudine, longitudine), pentru hartă
- [ ] Se verifică dacă există tabelele `insigna`, `insigna_obtinuta`, `recunoastere`, `folosire_boost` și `feedback`, iar cele care lipsesc se adaugă după raport
- [ ] Datele demo: coordonate pe toate acțiunile, câteva insigne obținute, un boost nefolosit, un feedback, acțiuni validate în mai multe regiuni (pentru butoaie și clasament)
- [ ] PR separat, mergeuit primul, ca să-i deblocheze pe ceilalți

**Insignele**
- [ ] La validarea unei participări, se verifică pragurile și se acordă insignele noi, în aceeași tranzacție cu XP-ul
- [ ] O insignă nu se acordă de două ori
- [ ] Endpoint cu insignele voluntarului (obținute și neobținute)
- [ ] Afișarea insignelor lângă containerul SGR

**Boost-ul (CF-C12)**
- [ ] La următoarea participare validată, voluntarul primește +10% XP, iar boost-ul se marchează ca folosit
- [ ] Boost-ul e valabil 30 de zile; unul expirat nu se mai aplică
- [ ] Folosirea se scrie în `folosire_boost`, în aceeași tranzacție cu XP-ul

**Containerul SGR**
- [ ] Când containerul se umple, se golește și începe din nou, iar voluntarul vede trecerea la nivelul următor

**Docker Compose**
- [ ] `docker compose up` pornește totul (MySQL, API, client, Mailpit), cu migrările și datele demo aplicate
- [ ] Pașii de pornire în README
- [ ] Testat pe laptopul de la prezentare

**Review-uri**
- [ ] Review pe server la PR-urile Dariei și ale lui Cezar

---

### Daria

**Adminul validează o acțiune `NEVALIDATA` (raport, 8.4 și E11)**
- [ ] Butonul „Validează” în tab-ul „Acțiuni nevalidate” din W10, spre W09
- [ ] W09 acceptă și adminul, nu doar coordonatorul acțiunii
- [ ] Coordonatorul nu mai poate valida după 7 zile; adminul poate
- [ ] Validarea făcută de admin se scrie în jurnalul de audit, cu adminul ca autor

**Recunoașterea (boost-ul) în W09**
- [ ] La validare, coordonatorul poate acorda o recunoaștere unui voluntar prezent
- [ ] Cel mult 3 recunoașteri pe acțiune
- [ ] Voluntarul vede boost-ul primit (și până când e valabil)

**Feedback-ul (CF-V21)**
- [ ] Ecranul de feedback: nota și un comentariu opțional
- [ ] Doar pentru o participare validată, în cel mult 14 zile de la validare, o singură dată pe acțiune
- [ ] +5 XP pe server, o singură dată
- [ ] Nota intră în scorul coordonatorului (F) — de verificat cu Cezar

**Istoricul (CF-V17)**
- [ ] Lista participărilor validate ale voluntarului: acțiunea, data, orele, XP-ul primit
- [ ] Calculat din înscrierile validate

**Notificările în aplicație (CF-V10, CF-C08)**
- [ ] Serviciul de notificări: scrie notificarea în aplicație și, unde e cazul, trimite e-mailul
- [ ] Notificări la: acțiune aprobată, respinsă, anulată sau validată; insignă nouă; boost primit
- [ ] Clopoțelul din meniu, cu numărul de necitite, lista notificărilor și marcarea ca citite
- [ ] Apelurile din codul lui Cezar (moderare, job) adăugate prin PR-ul tău; Cezar se uită peste el

**Notificările pe e-mail (ultimele, nu se văd în demo)**
- [ ] Interfața de e-mail în Application, implementarea în Infrastructure, configurată pe Mailpit
- [ ] Reamintirea către voluntar cu 24 h înainte de acțiune
- [ ] Reamintirile către coordonator la 3 și la 6 zile după acțiune
- [ ] E-mail către solicitant la decizia asupra cererii de coordonator: aprobare, respectiv respingere cu motivul (propunere a echipei, nu apare în raport)
- [ ] Mesajul de după trimiterea cererii de coordonator anunță că rezultatul vine pe e-mail

---

### Cezar

**Harta (A8, fără check-in)**
- [ ] Harta cu acțiunile aprobate, ca puncte (de exemplu, Leaflet)
- [ ] Click pe o acțiune → titlu, dată și link spre detalii (W03)
- [ ] Butoiul fiecărei regiuni pe hartă, cu procentul curățat
- [ ] Link în meniu; merge și pe mobil

**Butoiul pe regiune**
- [ ] Endpoint care întoarce, pentru fiecare regiune, procentul curățat
- [ ] Calculat doar din acțiunile validate

**Clasamentul (CF-V11)**
- [ ] Clasamentul voluntarilor după XP
- [ ] Voluntarul logat își vede locul, chiar dacă nu e în primii afișați

**Scorul și rangurile coordonatorului (raport, 3.5.9)**
- [ ] Scorul după formula din raport (P, T, A, F)
- [ ] Rangurile: Nou, Grădinar, Silvicultor, Păzitor al pădurii, după pragurile din raport
- [ ] Rangul afișat în W07, în lista de acțiuni și în detaliile acțiunii
- [ ] Lista de acțiuni se poate ordona după scorul coordonatorului

---

### Primul care termină

**Lista de utilizatori (CF-A03)**
- [ ] Tab în panoul adminului, cu toți utilizatorii: nume, e-mail, rol, status
- [ ] Căutare după nume sau e-mail, filtru după rol

---

### Final de sprint (14–15 decembrie)
- [ ] Toate PR-urile mergeuite în `main`
- [ ] Scenariul de demo merge cap-coadă pe o bază resetată, cu `docker compose up`: voluntarul se înscrie → acțiunea se termină → coordonatorul validează și dă un boost → voluntarul primește XP, insignă și notificare, containerul se umple → feedback → clasamentul și butoiul regiunii se actualizează → acțiunea apare pe hartă → rangul coordonatorului crește
- [ ] Fluxul acțiunii nevalidate: după 7 zile, o validează adminul
- [ ] Nicio eroare în consola browserului sau a serverului; paginile noi arată ok și pe mobil
