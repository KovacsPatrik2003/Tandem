# Tandem – issue tracker Docker Swarmon

A Tandem egy kétfős csapatra szabott, Jira-szerű feladatkezelő: projektek, drag & drop Kanban board, szűrhető backlog, markdown leírás és kommentek, címkék, valamint issue-nkénti teljes változástörténet. A repó a Felhőszámítás tárgy Docker Swarm projektfeladatához készült: az alkalmazás három együttműködő Swarm-szolgáltatásként fut, skálázható, a konténerek kiesését észrevétlenül átvészeli, és nyilvános HTTPS URL-en is elérhető.

**Technológia:** .NET 10 (ASP.NET Core Minimal API, EF Core + Npgsql, Identity cookie auth) · Vue 3 + Vite + TypeScript (Pinia, Tailwind CSS) · nginx · PostgreSQL 17 · Docker Swarm · GHCR (multi-arch image-ek: `linux/amd64`, `linux/arm64`) · Cloudflare Tunnel saját domainen.

**Nyilvános URL:** <https://tandem.kopa-app.com>

## Architektúra

```mermaid
flowchart LR
    user["Böngésző / mobil"] -- "HTTPS: tandem.kopa-app.com" --> cf["Cloudflare Tunnel<br/>(cloudflared, a stacken kívül)"]
    cf -- "http://127.0.0.1:8080" --> web
    host["Böngésző a hoston"] -- ":8080 (ingress routing mesh)" --> web
    subgraph stack["Swarm stack: tandemswarm"]
        web["web ×2<br/>nginx + Vue SPA"]
        api["api ×2<br/>.NET 10 API"]
        db[("db ×1<br/>PostgreSQL 17")]
        vol[["volume: tandemswarm_db-data"]]
        web -- "edge: tasks.api:8080<br/>(replikánkénti IP, failover)" --> api
        api -- "backend (internal): db:5432" --> db
        db --- vol
    end
```

| Service | Image | Replika | Háló | Publikus port | Healthcheck | Frissítés |
|---|---|---|---|---|---|---|
| `web` | `ghcr.io/kovacspatrik2003/tandem-web` (saját, nginx-unprivileged + SPA) | 2 | `edge` | 8080 (egyetlen) | `GET /healthz` | rolling, start-first, hibánál rollback |
| `api` | `ghcr.io/kovacspatrik2003/tandem-api` (saját, aspnet alpine) | 2 | `edge`, `backend` | – | `GET /health/live` | rolling, start-first, hibánál rollback |
| `db` | `postgres:17.12-alpine3.25` | 1 | `backend` (internal) | – | `pg_isready` | stop-first |

A három alkalmazásszolgáltatás (`web`, `api`, `db`) öt konténert futtat.

- **Név alapú kommunikáció:** az nginx a `tasks.api` névre proxyz (a Swarm DNS minden api-replika saját IP-jét visszaadja), az API a `db` névvel éri el az adatbázist. Csak a `web` publikál portot.
- **Hálók:** két overlay háló. Az `edge` köti össze a webet és az API-t; a `backend` (`internal: true`) csak az API-t és az adatbázist, így az adatbázisnak nincs kifelé útja.
- **Tárolás:** a `db-data` named volume a `node.labels.tandemswarm.db == true` címkéjű node-hoz kötve; az adatbázis mindig ugyanott indul újra.
- **Titkok:** Docker secretek (`db_password`, `seed_admin_password`, `seed_oktato_password`), a konténerben a `/run/secrets` alatt fájlként (memóriában) jelennek meg. Az API ezeket a fájlneveket konfigurációs kulcsként olvassa (`Database__Password`, `Seed__Users__0__Password`), így jelszó sem a repóban, sem környezeti változóban nincs.
- **Állapotmentes API:** a bejelentkezési cookie bármelyik replikán érvényes, mert a Data Protection kulcsok az adatbázisban vannak; induláskor a replikák egy PostgreSQL advisory lock alatt migrálnak, seedelnek és hozzák létre a kulcsot.
- **Észrevétlen failover:** ha egy api-replika kiesik, az nginx a kérést (GET-et, illetve a még el nem küldött kérést) 2 s-on belül a következő replikán próbálja újra; ha az általa ismert replikák mind hibáztak (a halott replika címét még legfeljebb 2 s-ig ismerheti), a GET egy utolsó próbát kap a service virtuális IP-jén (`api:8080`, IPVS), amelyből a Swarm a halott taskot azonnal kiveszi. A frontend GET-hiba esetén még egyszer újrapróbál. Szabályos leállításkor (SIGTERM) az API 15 s-ig még kiszolgálja a futó kéréseket (`stop_grace_period: 20s`).
- **Láthatóság:** minden API-válasz `X-Served-By` (pl. `tandemswarm_api.2`), minden nginx-válasz `X-Served-By-Web` fejlécet kap. A felület bal alsó sarka és a **System** oldal mutatja, melyik replika szolgált ki, élő „szívveréssel”, replikaváltás-listával, hibaszámlálóval és terheléselosztás-teszttel.

## Előfeltételek

- Docker Engine 24+ Swarm módban (manager node), Docker Desktop is megfelel; a deploy egyetlen node-on is működik.
- `bash` (a scriptek a macOS bash 3.2-vel is futnak), `curl`, `jq`, `openssl`.
- Az image-ek a GHCR-ben vannak. Ha a csomag privát: `docker login ghcr.io` a manager node-on (a deploy `--with-registry-auth`-tal továbbadja).

## Image-ek buildelése

Két saját, multi-stage Dockerfile van: [backend/Dockerfile](backend/Dockerfile) és [frontend/Dockerfile](frontend/Dockerfile). Minden base image pontos patch-verzióra rögzített (pl. `dotnet/aspnet:10.0.16-alpine3.25`, `nginx-unprivileged:1.29.8-alpine3.23`), mindkét runtime image nem root felhasználóval fut és saját `HEALTHCHECK`-et tartalmaz. `latest` tag sehol nincs.

- **CI (alapeset):** a GitHub Actions a `master`-re pusholt commitokból `sha-<commit>`, a `v*` git tagekből `1.2.3` tagű multi-arch image-et publikál a GHCR-re.
- **Kézi tartalék:**

```bash
docker login ghcr.io
scripts/build-push.sh 1.0.0
```

## Telepítés (deploy)

```bash
cp swarm.env.example swarm.env      # STACK_NAME, TANDEM_VERSION, WEB_PORT, PUBLIC_URL
scripts/swarm-init.sh               # docker swarm init (idempotens) + a db node címkéje
scripts/create-secrets.sh           # véletlen jelszavak Docker secretbe; a felhasználói jelszavakat egyszer kiírja
scripts/deploy.sh                   # docker stack deploy, megvárja, hogy minden replika healthy legyen
```

A `deploy.sh` a `docker stack deploy --with-registry-auth --prune -c stack.yml tandemswarm` parancsot futtatja (a `stack deploy` nem olvas `.env`-et, ezért a script exportálja a `swarm.env` értékeit). Ellenőrzés:

```bash
docker node ls
docker stack services tandemswarm
docker stack ps tandemswarm
```

A felület: http://127.0.0.1:8080. Belépés: `admin@example.com` vagy `oktato@example.com` a `create-secrets.sh` által kiírt jelszóval. Demóadat: `TANDEM_TEST_EMAIL=… TANDEM_TEST_PASSWORD=… scripts/seed-demo.sh`.

Egyéb műveletek:

| Parancs | Hatás |
|---|---|
| `TANDEM_VERSION=1.1.0 scripts/deploy.sh` | rolling update (start-first, hibánál automatikus rollback) |
| `scripts/demo.sh status \| kill-api \| stop-api \| kill-web \| scale-api 3 \| restart-db \| watch` | a bemutató kapcsolói |
| `scripts/teardown.sh [--volumes]` | a stack eltávolítása (a volume csak `--volumes`-szal, megerősítés után törlődik) |

## Nyilvános URL

Az alkalmazás a <https://tandem.kopa-app.com> címen érhető el. A saját domaint egy Cloudflare Tunnel (ingyenes csomag) köti a swarm node-hoz: a `cloudflared` kimenő kapcsolatot nyit a Cloudflare felé, és a domainre érkező kéréseket a stack publikált portjára (ingress routing mesh) továbbítja. A tunnel célja a hostra telepített `cloudflared` esetén `http://127.0.0.1:8080`; az éles Pi-n a `cloudflared` konténerként fut egy saját bridge hálón, onnan a host portja a háló átjáróján érhető el (`http://172.19.0.1:8080`). Így nem kell portot nyitni a routeren, a node NAT mögött is lehet, a TLS-t a Cloudflare adja, és az URL állandó. A tunnel beállítása (token, hostname → szolgáltatás) a Cloudflare felületén van, nem része a repónak.

Ellenőrzés: a válaszban a stack replikáinak fejlécei látszanak.

```bash
curl -sI https://tandem.kopa-app.com/api/auth/me    # 401, x-served-by: tandemswarm_api.N
```

A bemutató után a nyilvános elérés a tunnel leállításával szüntethető meg.

## Tesztelés

A kötelező tesztek scriptként futnak, a kimenetüket a [docs/evidence/](docs/evidence/) mappába is írják (`RESULT: PASS/FAIL` sorral):

```bash
export TANDEM_TEST_EMAIL=admin@example.com TANDEM_TEST_PASSWORD='…'
scripts/tests/run-all.sh            # --no-external: a 05-ös (nyilvános domain) teszt nélkül
```

| # | Teszt | Mit bizonyít |
|---|---|---|
| 01 | `01-functional.sh` | belépés, projekt és issue létrehozása a web belépési ponton át, visszaolvasás |
| 02 | `02-scale.sh` | az api 2 → 3 replika, mindhárom healthy, 30 kérésre mindhárom válaszol; vissza 2-re |
| 03 | `03-failover.sh` | folyamatos (5 kérés/s) bejelentkezett GET-terhelés alatt `docker kill`, `docker stop` és scale 1 → a Swarm pótolja a taskot, 0 hibás kérés |
| 04 | `04-persistence.sh [--full]` | az adatbázis-konténer újralétrehozása után (új konténer, ugyanaz a volume) az adat megvan; `--full`: teljes stack eltávolítás + újradeploy |
| 05 | `05-external.sh` | a `https://tandem.kopa-app.com` (`PUBLIC_URL`) a stacket éri el: `/healthz`, UI, API 401 a stack replikájának `X-Served-By` fejlécével |
| 06 | `06-session-failover.sh` | a loginolt replika kilövése után ugyanazzal a cookie-val 20 GET + 1 POST: nincs 401, nincs 5xx |

A felületen végzett funkcionális teszt és a mobilinternetes elérés képernyőképei szintén a `docs/evidence/` mappába kerülnek.
Az alkalmazás saját tesztjei: `cd backend && dotnet test` (Testcontainers, Docker kell), frontend: `npm run lint`, `npm run type-check`, `npm run build-only`.

## Ismert korlátozások

- Egy node-on nincs node-szintű magas rendelkezésre állás: a hibatűrési teszt konténer-, nem gépkiesést bizonyít.
- Az adatbázis egy példányban fut, nincs replikálva; a kiesése alatt az API nem tud adatot kiszolgálni (a session viszont megmarad, mert a kulcsok az adatbázisban vannak).
- Az adatbázis újraindulása után minden API-replika első néhány kérése, amely a poolban maradt, már lezárt kapcsolatot kap, `500`-as hibát adhat (`57P01: terminating connection due to administrator command`); utána a replika magától helyreáll. Automatikus újrapróbálkozás (`EnableRetryOnFailure`) nincs bekapcsolva.
- A nyilvános URL csak addig él, amíg a swarm node és a Cloudflare Tunnel (`cloudflared`) fut.
- Linuxon a Swarm ingress csak IPv4-en továbbít: a `localhost` (`::1`) a publikált porton elfogadja a kapcsolatot, de nem válaszol. A hoston ezért mindenhol `127.0.0.1:8080` szerepel.
- A web service publikált portját futás közben nem érdemes módosítani, mert a Docker ingress terheléselosztója beragadhat; portváltáskor a `web` service-t el kell távolítani (`docker service rm tandemswarm_web`), majd újra telepíteni (`scripts/deploy.sh`).
- A `POSTGRES_PASSWORD_FILE` csak a volume első inicializálásakor hat: a `db_password` secret cseréje nem változtatja meg a meglévő adatbázis jelszavát.
- A GET-kéréseket az nginx a másik replikára irányítja, de egy kilövés pillanatában már elküldött írás (POST/PUT) hibát adhat; az újrapróbálás már a másik replikára megy.
- A CLI-vel végzett skálázás (`docker service scale`) eltér a `stack.yml`-től; a következő `deploy.sh` visszaállítja a fájlban megadott replikaszámot.
- Start-first rolling update alatt a régi és az új API egyszerre fut, ezért a migrációknak visszafelé kompatibilisnek kell lenniük.
- Az ingress port minden interfészen nyitva van, és a Docker megkerüli az `ufw`-t: VPS-en a szolgáltató tűzfala kell, vagy NAT mögötti gép.

## Lokális fejlesztés Compose-zal

A Compose-os fejlesztői környezet változatlanul megmaradt:

```bash
cp .env.example .env
docker compose up --build            # dev: dotnet watch + Vite HMR; UI: http://127.0.0.1:8080, Scalar: http://localhost:5098/scalar
docker compose -f docker-compose.yml up --build   # a production image-ek lokálisan
```

A Swarm stack és a Compose projekt ne fusson egyszerre ugyanazon a porton (`WEB_PORT`). A stack neve szándékosan `tandemswarm`, így nem csatolja fel a Compose-os `tandem_db-data` volume-ot. A projekt felépítése és a konvenciók: [CLAUDE.md](CLAUDE.md).

## Dokumentáció

- [docs/dokumentacio.md](docs/dokumentacio.md) – a beadandó dokumentáció (PDF-be exportálva: `docs/dokumentacio.pdf`)
- [docs/bemutato.md](docs/bemutato.md) – a bemutató forgatókönyve
