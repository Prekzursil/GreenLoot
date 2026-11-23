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
| MySqlConnector | fixat pe 2.6.2 | versiunea 2.4.0 adusă de Pomelo are o vulnerabilitate cunoscută
