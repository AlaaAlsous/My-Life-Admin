# MyLife Admin

![.NET](https://img.shields.io/badge/.NET-10.0-512BD4?logo=dotnet&logoColor=white)
![C#](https://img.shields.io/badge/C%23-239120?logo=csharp&logoColor=white)
![ASP.NET Core](https://img.shields.io/badge/ASP.NET%20Core-5C2D91?logo=dotnet&logoColor=white)
![Angular](https://img.shields.io/badge/Angular-DD0031?logo=angular&logoColor=white)
![TypeScript](https://img.shields.io/badge/TypeScript-3178C6?logo=typescript&logoColor=white)
![Tailwind CSS](https://img.shields.io/badge/Tailwind%20CSS-06B6D4?logo=tailwindcss&logoColor=white)
![PostgreSQL](https://img.shields.io/badge/PostgreSQL-4169E1?logo=postgresql&logoColor=white)
![Docker](https://img.shields.io/badge/Docker-2496ED?logo=docker&logoColor=white)
![Azure](https://img.shields.io/badge/Azure-0078D4?logo=microsoftazure&logoColor=white)
![Azure SQL](https://img.shields.io/badge/Azure%20SQL-CC2927?logo=microsoftsqlserver&logoColor=white)
![Azure Blob Storage](https://img.shields.io/badge/Azure%20Blob%20Storage-008AD7?logo=microsoftazure&logoColor=white)
![Azure OpenAI](https://img.shields.io/badge/Azure%20OpenAI-0078D4?logo=openai&logoColor=white)
![Azure Document Intelligence](https://img.shields.io/badge/Azure%20Document%20Intelligence-0078D4?logo=microsoftazure&logoColor=white)
![Entity Framework Core](https://img.shields.io/badge/EF%20Core-68217A?logo=dotnet&logoColor=white)
![JWT](https://img.shields.io/badge/JWT-000000?logo=jsonwebtokens&logoColor=white)
![xUnit](https://img.shields.io/badge/xUnit-512BD4?logo=dotnet&logoColor=white)
![Vitest](https://img.shields.io/badge/Vitest-6E9F18?logo=vitest&logoColor=white)
![Playwright](https://img.shields.io/badge/Playwright-2EAD33?logo=playwright&logoColor=white)
![GitHub Actions](https://img.shields.io/badge/GitHub%20Actions-2088FF?logo=githubactions&logoColor=white)
![License](https://img.shields.io/badge/License-MIT-green)

#### Startsida

![Startsida](Assets/Home%20Page.png)

#### Dashboard

![Dashboard](Assets/Dashboard.png)

#### Dokument

![Dokument](Assets/Documents.png)

#### Händelser

![Händelser](Assets/Events.png)

#### Inställningar

![Inställningar](Assets/Settings.png)

## Beskrivning

MyLife Admin är en webbapplikation för att samla vardagsadministration på ett ställe - dokument, viktiga datum och påminnelser.

Systemet låter användare skapa ett konto, ladda upp dokument, hålla koll på utgångsdatum via en kalender och få e-postpåminnelser.
Allt presenteras överskådligt via en dashboard, med möjlighet att ställa frågor till en AI-assistent om sina dokument.

Systemet låter användare:

- Skapa konto och logga in (JWT) för att komma åt sina personliga sidor
- Ladda upp, sök, visa, redigera, ladda ner och radera dokument
- Få en kalenderhändelse automatiskt skapad från ett dokuments utgångsdatum
- Skapa och hantera påminnelser med e-postaviseringar (bakgrundstjänst)
- Bevaka priset på en produkt via en länk och få mejl när det ändras
- Se en dashboard med nyligen tillagda dokument, kommande händelser och senaste påminnelser
- Chatta med en AI-assistent (globalt och per dokument) med webbsökning
- Mörkt läge och e-postnotiser som sparas per användare
- Installera appen på mobil och dator

---

## Funktioner

### Dokument

- Ladda upp dokument (PDF och bilder, max 10 MB)
- Sök, visa, redigera, ladda ner och radera dokument
- Utgångsdatum skapar automatiskt en kalenderhändelse
- AI-baserad dokumentanalys med automatisk textutvinning och metadataförslag (Poppler och Tesseract, eller Azure Document Intelligence)
- Fillagring på disk eller i Azure Blob Storage, högst 50 MB per användare och 5 GB för alla tillsammans (går att ändra)

### Kalender & Händelser

- Skapa, uppdatera och ta bort händelser
- Automatisk händelse från dokuments utgångsdatum
- Filtrera händelser per tidsintervall

### Påminnelser

- Skapa och hantera påminnelser kopplade till event eller dokument
- E-postaviseringar skickas när en påminnelse infaller
- Bakgrundstjänst (`ReminderBackgroundService`) som skickar e-post
- Misslyckade utskick görs om efter 5 min, 30 min, 2 h, 6 h och 24 h

### Prisbevakning

- Klistra in länken till en produkt, så läser appen namnet och priset
- `PriceWatchBackgroundService` kontrollerar priset var sjätte timme och mejlar när det går upp eller ner
- Priset läses från sidans schema.org-data (JSON-LD eller microdata) eller metataggar. Sidor utan sådana uppgifter går inte att bevaka
- Butiker som spärrar automatiska besök går inte att bevaka. En länk från en prisjämförelsesajt kan fungera i stället
- Högst 20 produkter per användare (går att ändra)
- Servern öppnar bara publika IPv4-adresser på port 80 och 443, aldrig adresser i det egna nätverket

### Dashboard

- Nyligen tillagda dokument
- Kommande händelser
- Senaste påminnelser

### AI-chatt

- Global chatt och chatt per dokument
- Webbsökning om AI-tjänsten är konfigurerad och stödjer det
- Chathistorik sparas per dokument
- Högst 10 AI-anrop per användare och dag, och 45 för hela appen (går att ändra)

### Konto & Inställningar

- Registrering och inloggning (JWT)
- Glömt lösenord: länk via e-post som gäller en gång och i 30 minuter
- Ett nytt lösenord loggar ut alla enheter
- Mörkt läge och e-postnotiser sparas per användare

### Gränssnitt

- Dark / Light mode
- Responsiv design (mobil, tablet, desktop)
- Bekräftelsedialoger för destruktiva åtgärder
- AI-chattwidget

---

## Arkitektur

Projektet är uppdelat i tre delar:

### Backend

- ASP.NET Core (minimal API)
- Entity Framework Core
- JWT-autentisering
- SQLite (development)
- PostgreSQL eller SQL Server / Azure SQL (production)
- Fillagring på disk eller i Azure Blob Storage
- OpenAI-kompatibel AI-tjänst, till exempel Azure OpenAI eller Groq (valfri)
- Poppler och Tesseract, eller Azure Document Intelligence, för att läsa dokument

### Frontend

- Angular (standalone-komponenter)
- Tailwind CSS
- Responsiv UI
- Sidebar navigation
- AI-chattwidget

### Tester

- **Backend-tester** (xUnit, Moq, EF Core InMemory) — `My-Life-Admin-Backend.Tests`
- **Frontend-tester** (Vitest) — i `My-Life-Admin-Frontend`
- **E2E-tester** (Playwright) — `E2E`

---

### API Endpoints

#### Auth

- `POST /api/auth/register` → Registrera konto
- `POST /api/auth/login` → Logga in (returnerar JWT)
- `POST /api/auth/forgot-password` → Skicka en länk för att välja ett nytt lösenord
- `POST /api/auth/reset-password` → Välj ett nytt lösenord med länken
- `GET /api/auth/registration` → Visar om en inbjudningskod krävs

---

#### Dokument

- `GET /api/documents/` → Hämta alla dokument
- `GET /api/documents/search` → Sök dokument
- `GET /api/documents/expiring` → Hämta dokument som snart går ut
- `GET /api/documents/{id}` → Hämta dokument
- `GET /api/documents/{id}/file` → Ladda ner dokumentfil
- `POST /api/documents/` → Ladda upp dokument
- `PUT /api/documents/{id}` → Uppdatera dokument
- `DELETE /api/documents/{id}` → Ta bort dokument
- `POST /api/documents/{id}/analyze` → Analysera dokument (AI)

---

#### Händelser

- `GET /api/events/` → Hämta alla händelser
- `GET /api/events/{id}` → Hämta händelse
- `POST /api/events/` → Skapa händelse
- `PUT /api/events/{id}` → Uppdatera händelse
- `DELETE /api/events/{id}` → Ta bort händelse

---

#### Påminnelser

- `GET /api/reminders/` → Hämta alla påminnelser
- `GET /api/reminders/pending` → Hämta väntande påminnelser
- `GET /api/reminders/{id}` → Hämta påminnelse
- `POST /api/reminders/` → Skapa påminnelse
- `PUT /api/reminders/{id}` → Uppdatera påminnelse
- `DELETE /api/reminders/{id}` → Ta bort påminnelse

---

#### Priser

- `GET /api/prices/` → Hämta bevakade produkter
- `POST /api/prices/` → Bevaka en produkt (`url`)
- `POST /api/prices/{id}/check` → Kontrollera priset nu
- `DELETE /api/prices/{id}` → Sluta bevaka en produkt

---

#### Dashboard

- `GET /api/dashboard` → Hämta dashboardöversikt

---

#### Chatt

- `POST /api/chat/` → Skicka meddelande (globalt eller per dokument)
- `GET /api/chat/history` → Hämta chathistorik

---

#### Inställningar

- `GET /api/settings/` → Hämta användarinställningar
- `PUT /api/settings/` → Uppdatera användarinställningar

#### Övrigt

- `GET /api/health` → Hälsokontroll (kräver ingen inloggning)

---

#### App Admin

Finns bara när `ADMIN_API_KEY` är satt, och bara på port `8090`. Varje anrop måste ha headern `Authorization: Bearer <ADMIN_API_KEY>`. Se [Styra appen från App Admin](#styra-appen-från-app-admin).

- `GET /admin/v1/status` → Hämta inställningar och användning
- `PATCH /admin/v1/settings` → Ändra gränser, AI-paus och nya konton
- `GET /admin/v1/invites` → Hämta inbjudningskoder
- `POST /admin/v1/invites` → Skapa inbjudningskod
- `DELETE /admin/v1/invites/{id}` → Ta bort inbjudningskod
- `GET /admin/v1/accounts` → Hämta konton
- `DELETE /admin/v1/accounts/{id}` → Ta bort konto

---

## Projektstruktur

```text
My-Life-Admin/
├─ Dockerfile
├─ .dockerignore
├─ .gitignore
├─ LICENSE
├─ README.md
├─ .github/
│  └─ workflows/                 tester, versioner och deploy
├─ Assets/                       skärmbilder
├─ My-Life-Admin-Backend/
│  ├─ MyLife-Admin.csproj
│  ├─ Program.cs
│  ├─ appsettings.json
│  ├─ appsettings.Development.json
│  ├─ Admin/                     admin-delen för App Admin
│  ├─ Ai/                        AI-chatt, dokumentanalys och AI-gränser
│  ├─ Data/                      databaskontexter för varje databas
│  ├─ DTOs/
│  ├─ Endpoints/                 API:ts adresser
│  ├─ Migrations/
│  │  └─ Postgres/
│  ├─ Models/
│  ├─ Options/                   inställningar
│  ├─ Prices/                    läser priser från butikers sidor
│  ├─ Properties/
│  ├─ Repositories/              läser och skriver i databasen
│  ├─ Services/                  regler, påminnelser och e-post
│  └─ Storage/                   filer på disk eller i Azure Blob Storage
├─ My-Life-Admin-Backend.Tests/  backend-tester
├─ My-Life-Admin-Frontend/
│  ├─ angular.json
│  ├─ package.json
│  ├─ public/
│  └─ src/
│     ├─ index.html
│     ├─ main.ts
│     ├─ styles.css
│     ├─ environments/
│     └─ app/
│        ├─ auth/                inloggningens token och skyddade sidor
│        ├─ chat/
│        ├─ dashboard/
│        ├─ documents/
│        ├─ events/              kalender och påminnelser
│        ├─ landing/             startsidan
│        ├─ layout/
│        ├─ login/
│        ├─ models/
│        ├─ password-reset/
│        ├─ prices/              prisbevakning
│        ├─ register/
│        ├─ settings/
│        └─ shared/              gemensamma delar
└─ E2E/                          Playwright-tester
```

---

## Flöde i systemet

- Registrera konto
- Logga in (få JWT)
- Ladda upp dokument
- AI-analys ger förslag på metadata
- Utgångsdatum skapar automatiskt en händelse
- Skapa påminnelser med e-postavisering
- Övervaka allt via dashboarden

## Så här kör du programmet

```
cd My-Life-Admin-Backend
$env:Jwt__SigningKey = "byt-till-en-lang-slumpmassig-hemlighet"
dotnet run
```

Öppna en annan terminal för frontend:

```
cd My-Life-Admin-Frontend
npm install
npm start
```

Öppna `http://localhost:4200`.

### E2E-tester

Testerna bygger och startar appen själva på port 5199, med en egen databas som tas bort efteråt. De kräver Node 22.18 eller senare.

```
npm ci --prefix My-Life-Admin-Frontend
cd E2E
npm ci
npx playwright install chromium
npm test
```

## Konfiguration

- Lokal databas (development): SQLite `Data/mylife.db`
- JWT-signeringsnyckel: `Jwt__SigningKey` (miljövariabel eller user-secrets)
- Produktion:
  - PostgreSQL (`DATABASE_URL`), eller Azure SQL Server (`ConnectionStrings__SqlServerConnection`)
  - Filer på disk, eller Azure Blob Storage (`FileStorage__ConnectionString`)

### AI-chatt

Fungerar med Azure OpenAI och andra OpenAI-kompatibla tjänster, till exempel Groq.

- `Ai:Endpoint` - till exempel `https://din-resurs.openai.azure.com/openai/v1`
- `Ai:ApiKey` - API-nyckeln
- `Ai:Deployment` - deployment-namnet (inte modellnamnet)

Alla tre måste anges för att aktivera AI-chatten. Om alla är tomma svarar API:t med en platshållartext; om bara några är angivna startar inte API:t.

Valfritt: `Ai:SystemPrompt`, `Ai:MaxHistoryMessages` (standard 20) och `Ai:MaxOutputTokens` (standard 800).

Antalet AI-anrop per dag begränsas av `Ai:DailyRequestsPerUser` (standard 10) och `Ai:DailyRequestsTotal` (standard 45, för alla användare tillsammans). Chattfrågor och dokumentanalyser räknas ihop, och dagen byts vid midnatt UTC. När gränsen är nådd fungerar resten av appen, och dokument läses utan AI.

```
dotnet user-secrets set "Ai:Endpoint" "https://din-resurs.openai.azure.com/openai/v1"
dotnet user-secrets set "Ai:ApiKey" "DIN_API_NYCKEL"
dotnet user-secrets set "Ai:Deployment" "DIN_DEPLOYMENT"
```

### Dokumentanalys

Ger automatisk textutvinning och förslag på metadata vid dokumentuppladdning.

**Viktigt:** Dokumentanalysen görs i två steg:

1. **Textläsning (OCR):** Azure Document Intelligence används när `DocumentIntelligence:Endpoint` och `DocumentIntelligence:ApiKey` finns. Annars läses dokumentet lokalt med Poppler och Tesseract, om `LocalOcr:Enabled` är `true`. Den är avstängd som standard men påslagen i Docker-imagen. Är ingen av dem inställd fyller du i uppgifterna själv.
2. **AI-tjänsten** (samma `Ai:Endpoint`, `Ai:ApiKey`, `Ai:Deployment` som ovan) strukturerar texten till titel, kategori, utgångsdatum och beskrivning.

Endast `DocumentIntelligence`-inställningarna är specifika; OpenAI-inställningarna återanvänds från chatt-konfigurationen. Valfritt: `DocumentIntelligence:ModelId` (standard `prebuilt-read`).

```
dotnet user-secrets set "DocumentIntelligence:Endpoint" "https://din-resurs.cognitiveservices.azure.com/"
dotnet user-secrets set "DocumentIntelligence:ApiKey" "DIN_API_NYCKEL"
```

### E-post (SMTP)

Används för påminnelser, prisändringar och för länken som återställer ett glömt lösenord. Länken går till adressen i `PublicUrl`.
Utan SMTP skrivs länken i loggen under utveckling.

```
dotnet user-secrets set "Email:SmtpHost" "smtp.gmail.com"
dotnet user-secrets set "Email:SmtpPort" "587"
dotnet user-secrets set "Email:Username" "din-epost@gmail.com"
dotnet user-secrets set "Email:Password" "DITT_APPLOSENORD"
dotnet user-secrets set "Email:FromEmail" "din-epost@gmail.com"
```

## CI/CD (GitHub Actions)

Projektet har fem workflows i `.github/workflows/`:

| Workflow         | Fil                    | Körs                                  | Gör                                                                                                 |
| ---------------- | ---------------------- | ------------------------------------- | --------------------------------------------------------------------------------------------------- |
| Code Quality     | `code.quality.yml`     | Push, PR mot `release` och manuellt   | Kontrollerar formatering (Prettier, `dotnet format`) och bygger frontend och backend utan varningar |
| Tests            | `tests.yml`            | Push, PR mot `release` och manuellt   | Kör backend-tester (xUnit) och frontend-tester (Vitest)                                             |
| E2E (Playwright) | `e2e.yml`              | Varje natt och manuellt               | Startar appen och kör Playwright-tester i Chromium                                                  |
| Semantic Version | `semantic-version.yml` | När en pull request mot `main` mergas | Skapar en ny versionstagg (`vX.Y.Z`) utifrån PR:ens etiketter                                       |
| Deploy to Azure  | `deploy.yml`           | Manuellt                              | Bygger och deployar appen till Azure App Service                                                    |

## Köra med Docker och PostgreSQL

`Dockerfile` bygger frontend och backend till en image som lyssnar på port 8080. Hälsokontroll: `/api/health`.
Dokument sparas i `/app/Data`, som behöver en volym för att finnas kvar efter en ny deploy.
Tabellerna skapas automatiskt när appen startar.

| Inställning                        | Krävs | Beskrivning                                                                                     |
| ---------------------------------- | ----- | ----------------------------------------------------------------------------------------------- |
| `DATABASE_URL`                     | Ja    | `postgres://user:password@host:5432/databas`                                                    |
| `Jwt__SigningKey`                  | Ja    | Lång slumpad hemlighet (minst 32 tecken)                                                        |
| `Registration__Code`               | Nej   | Inbjudningskod för att skapa konto. Tom betyder att vem som helst kan registrera sig            |
| `ClientIpHeader`                   | Nej   | Headern där en proxy skickar besökarens IP-adress, för gränsen för inloggningsförsök            |
| `Ai__Endpoint`                     | Nej   | Till exempel `https://api.groq.com/openai/v1`                                                   |
| `Ai__ApiKey`                       | Nej   | API-nyckeln                                                                                     |
| `Ai__Deployment`                   | Nej   | Till exempel `openai/gpt-oss-120b`                                                              |
| `Ai__WebSearchTool`                | Nej   | `browser_search` för Groq, `web_search` för Azure OpenAI (standard), tom stänger av webbsökning |
| `Ai__ReasoningEffort`              | Nej   | `low` rekommenderas för Groq                                                                    |
| `Ai__MaxHistoryMessages`           | Nej   | Lägre värde, till exempel 6, passar tjänster med låga gränser                                   |
| `Ai__DailyRequestsPerUser`         | Nej   | AI-anrop per användare och dag (standard 10)                                                    |
| `Ai__DailyRequestsTotal`           | Nej   | AI-anrop per dag för hela appen (standard 45)                                                   |
| `FileStorage__MaxMegabytesPerUser` | Nej   | Hur många MB filer varje användare får spara (standard 50)                                      |
| `FileStorage__MaxMegabytesTotal`   | Nej   | Hur många MB filer alla användare får spara tillsammans (standard 5120, alltså 5 GB)            |
| `PriceWatch__CheckIntervalHours`   | Nej   | Hur många timmar det går mellan priskontrollerna (standard 6)                                   |
| `PriceWatch__MaxPerUser`           | Nej   | Hur många produkter varje användare får bevaka (standard 20)                                    |
| `ADMIN_API_KEY`                    | Nej   | Nyckeln för App Admin (minst 32 tecken). Tom stänger av admin-delen                             |
| `Email__*`                         | Nej   | Se E-post (SMTP). Utan dem skickas inga mejl alls                                               |
| `PublicUrl`                        | Nej   | Appens adress, till exempel `https://example.com`. Krävs för Glömt lösenord                     |

### Styra appen från App Admin

Med `ADMIN_API_KEY` startar en admin-del på port `8090`. Där kan App Admin läsa status, ändra gränser, pausa AI, öppna eller stänga för nya konton och skapa inbjudningskoder som fungerar en gång i 7 dagar. Där kan App Admin också lista kontona och ta bort dem.

- Porten ska bara nås inom serverns interna nätverk. Lägg den aldrig under **Ports Exposes** eller **Port Mappings** i Coolify.
- Listan visar varje kontos e-postadress, när det skapades och hur mycket det lagrar. Namn, lösenord, dokument och annat innehåll visas aldrig.
- Ett borttaget konto försvinner med dokument, filer, händelser, påminnelser, prisbevakningar, chatt, inställningar och AI-räknare. Personen loggas ut direkt på alla enheter, och pågående anrop avbryts. Det går inte att ångra.
- Tills en inställning ändras från App Admin gäller `Registration__Code`, `Ai__DailyRequests*` och `FileStorage__MaxMegabytes*`. Därefter gäller de sparade värdena i databasen, även efter en omstart.
- `Registration__Code` fungerar bredvid engångskoderna så länge kod krävs.

Utan `DocumentIntelligence`-inställningar läser appen dokument lokalt med Poppler, Tesseract och libheif, som ingår i imagen.

## Publicering till Azure

Programmet deployas via GitHub Actions (`.github/workflows/deploy.yml`), som startas manuellt.

Secrets som krävs:

- `AZURE_CREDENTIALS`
- `AZURE_SQL_CONNECTION_STRING`
- `AZURE_STORAGE_CONNECTION_STRING`
- `JWT_SIGNING_KEY`
- SMTP-, AI- och Document Intelligence-hemligheter (valfria)

Workflowen bygger frontend, publicerar backend, kopierar frontend till `wwwroot`, deployar till Azure Web App, konfigurerar app-inställningar och kör EF Core-migreringar.

---

## Tekniker

- ASP.NET Core (minimal API)
- Angular
- Tailwind CSS
- Entity Framework Core
- SQLite / PostgreSQL / SQL Server
- Azure (App Service, SQL, Blob Storage, OpenAI, Document Intelligence)
- JWT
- xUnit / Moq / Vitest / Playwright
- GitHub Actions

---

## English Summary

MyLife Admin is a web application that collects everyday administration in one place: documents, important dates and reminders. Users create an account, upload documents, follow expiry dates in a calendar and get reminders by email. A dashboard shows recent documents, upcoming events and reminders. The user interface is in English.

The app can read uploaded documents and suggest a title, category, expiry date and description. An expiry date creates a calendar event automatically. Users can also ask an AI assistant about their documents. They can also paste a link to a product and get an email when its price changes. The number of AI requests per day and the amount of stored files are limited.

The backend is built with ASP.NET Core and Entity Framework Core, and the frontend with Angular and Tailwind CSS. Sign-in uses JWT. Data is stored in SQLite during development and in PostgreSQL or Azure SQL in production, and files on disk or in Azure Blob Storage. The app runs with Docker or on Azure App Service, and is tested with xUnit, Vitest and Playwright.

---

## Utvecklare

- Alaa Alsous
- Jesper Flodkvist Olofsson
- Johan Norgren
- Max Holmström
