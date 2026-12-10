---
title: "Tandem – többkonténeres webalkalmazás Docker Swarmon"
subtitle: "Felhőszámítás – Docker Swarm projektfeladat"
lang: hu
---

# Összefoglaló

A projekt a Tandem nevű, Jira-szerű feladatkezelő alkalmazást telepíti Docker Swarm környezetbe. Az alkalmazás három együttműködő szolgáltatásból áll (webes felület, API, adatbázis), az állapotmentes rétegek két-két replikával futnak, a konténerek kiesését a Swarm automatikusan pótolja, és az alkalmazás egy Cloudflare Tunnelen keresztül saját domainen, nyilvános HTTPS URL-en is elérhető. A telepítés rögzített verziójú, a GHCR registryben tárolt image-ekből, scriptekkel reprodukálhatóan történik; a kötelező teszteket szintén scriptek futtatják és dokumentálják.

A forráskód: <https://github.com/KovacsPatrik2003/Tandem>. A nyilvános URL: <https://tandem.kopa-app.com>. A demó belépési adatai a beadásban szerepelnek (a jelszavak nem kerülnek a repóba).

# Az alkalmazás

A Tandem kétfős csapatra szabott issue tracker. A felhasználó projekteket hoz létre, azokban issue-kat (feladat, hiba, story) vesz fel, a Kanban boardon drag & droppal mozgatja őket az állapotok között, a backlogban szűr, markdown leírást és kommentet ír, címkéket rendel hozzájuk; minden mezőváltozás a változástörténetbe kerül. Regisztráció nincs: a felhasználókat az API az első induláskor a konfigurációból hozza létre (`admin@example.com`, `oktato@example.com`).

A Swarm-bemutatóhoz az alkalmazás egy **System** oldalt is kapott: megmutatja, melyik web- és api-replika szolgálta ki az utolsó kérést, 2 másodpercenként „szívverés”-kérést küld, listázza a replikaváltásokat, számolja a sikertelen kéréseket, és egy gombnyomásra 20 kéréssel szemlélteti a terheléselosztást.

# Architektúra

```mermaid
flowchart LR
    user["Böngésző / mobil"] -- "HTTPS: tandem.kopa-app.com" --> cf["Cloudflare Tunnel<br/>(cloudflared, a stacken kívül)"]
    cf -- "a node 8080-as portja" --> web
    host["Böngésző a hoston"] -- ":8080 (ingress)" --> web
    subgraph stack["Swarm stack: tandemswarm"]
        web["web ×2<br/>nginx + Vue SPA"]
        api["api ×2<br/>.NET 10 API"]
        db[("db ×1<br/>PostgreSQL 17")]
        vol[["volume: tandemswarm_db-data"]]
        web -- "edge: tasks.api:8080" --> api
        api -- "backend (internal): db:5432" --> db
        db --- vol
    end
```

| Szolgáltatás | Szerep | Image | Replika | Háló | Port |
|---|---|---|---|---|---|
| `web` | felhasználói felület és HTTP belépési pont: nginx kiszolgálja a Vue SPA-t és proxyzza az `/api` kéréseket | `tandem-web` (saját) | 2 | `edge` | 8080, egyedüli publikált port |
| `api` | üzleti logika, hitelesítés, REST API | `tandem-api` (saját) | 2 | `edge`, `backend` | – |
| `db` | tartós adattárolás | `postgres:17.12-alpine3.25` | 1 | `backend` | – |

A kérés útja: böngésző → (Cloudflare Tunnel →) a node 8080-as portja (ingress routing mesh) → `web` → nginx → `tasks.api:8080` → API → `db:5432`. A szolgáltatások kizárólag a Swarm belső DNS-ében regisztrált nevükkel hivatkoznak egymásra.

# Image-ek és reprodukálhatóság

Mindkét saját image többlépcsős (multi-stage) Dockerfile-ból készül:

- **`tandem-api`** ([backend/Dockerfile](../backend/Dockerfile)): a `dotnet/sdk:10.0.405-alpine3.25` image-ben fordul, a futtató réteg a `dotnet/aspnet:10.0.16-alpine3.25`; nem root felhasználóval fut, `HEALTHCHECK`-kel és OCI címkékkel. A verziószám build argumentumként (`APP_VERSION`) kerül az assemblybe és a környezetbe.
- **`tandem-web`** ([frontend/Dockerfile](../frontend/Dockerfile)): a frontend a `node:24.24.0-alpine3.25` image-ben buildel, a futtató réteg az `nginxinc/nginx-unprivileged:1.29.8-alpine3.23` (nem root, 8080-as port). Az nginx konfiguráció sablon, amelyet az image induláskor `envsubst`-tel tölt ki (`API_UPSTREAM`).

Minden base image pontos patch-verzióra rögzített, az alkalmazás image-ek `1.0.0` jellegű vagy `sha-<commit>` tagot kapnak; `latest` tag sehol nincs. Az image-eket a GitHub Actions CI építi `linux/amd64` és `linux/arm64` platformra, és a GHCR-be (`ghcr.io/kovacspatrik2003/tandem-{api,web}`) publikálja; tartalékként a `scripts/build-push.sh` ugyanezt kézzel elvégzi.
# Hálózat, adattárolás és biztonság

- **Hálózat:** két overlay háló. Az `edge` a web és az API közös hálója; a `backend` `internal: true` beállítású, csak az API és az adatbázis tagja, így az adatbázisnak nincs útja a külvilág felé. Egyetlen port publikált: a `web` 8080-as portja az ingress routing meshen.
- **Adattárolás:** a PostgreSQL adatkönyvtára a `tandemswarm_db-data` named volume-on van. Mivel a volume node-hoz kötött, az adatbázis placement constraint-tel (`node.labels.tandemswarm.db == true`) mindig ugyanazon a node-on indul. A frissítési sorrend `stop-first`, így két PostgreSQL-folyamat soha nem használja egyszerre az adatkönyvtárat.
- **Titokkezelés:** az adatbázis-jelszó és a két felhasználói jelszó Docker secret (`db_password`, `seed_admin_password`, `seed_oktato_password`), amelyeket a `scripts/create-secrets.sh` véletlen értékkel hoz létre. A konténerekben ezek a `/run/secrets` alatt memóriában lévő fájlként jelennek meg: a PostgreSQL a `POSTGRES_PASSWORD_FILE`-on át olvassa, az API pedig a fájlnevet konfigurációs kulcsként kezeli (`Database__Password`, `Seed__Users__0__Password`). A repóban és a környezeti változókban nincs jelszó, a tesztfelhasználók `example.com` címűek.
- **Egyéb:** mindkét saját image nem root felhasználóval fut; az nginx minden válaszra biztonsági fejléceket tesz (`X-Content-Type-Options`, `X-Frame-Options`, `Referrer-Policy`); a cookie `HttpOnly` és `SameSite=Lax`; a Cloudflare Tunnel csak kimenő kapcsolatot nyit, a routeren nincs nyitott port.

# Skálázás és hibatűrés

A `web` és az `api` állapotmentes, ezért tetszőleges replikaszámmal futhat:

- **Session bármelyik replikán:** a bejelentkezési cookie-t az ASP.NET Data Protection kulcsai védik, amelyek az adatbázisban vannak, így minden replika elfogadja. Az indulási teendőket (migráció, felhasználók létrehozása, az első kulcs generálása) a replikák egy PostgreSQL advisory lock alatt, egymás után végzik, mert a Swarm nem ismeri a `depends_on`-t, és az API megvárja az adatbázist.
- **Healthcheck:** az API healthcheckje a függőség nélküli `/health/live`, így egy adatbázis-újraindítás nem indítja újra az összes API-t; a `/health` az adatbázist is ellenőrzi. Mindhárom service-nek van healthcheckje és `restart_policy: any` szabálya.
- **Észrevétlen failover:** az nginx a `tasks.api` DNS-nevet 2 másodpercenként újraoldja, és a replikák saját IP-ire osztja a kéréseket. Ha egy replika nem válaszol (2 s kapcsolódási időkorlát) vagy 502/503/504-et ad, a kérést a következő replikára küldi. Mivel az nginx egy kilőtt replika címét a DNS-frissítésig még ismerheti, és a tesztek szerint ilyenkor előfordult, hogy a hibás próba után nem talált élő replikát, a GET-kérések egy utolsó próbát kapnak a service virtuális IP-jén (`api:8080`); ebből az IPVS-ből a Swarm a halott taskot azonnal kiveszi. Írási kérést (POST/PUT) az nginx csak akkor ismétel, ha még nem küldte el. A frontend GET-hiba esetén 300 ms múlva még egyszer próbálkozik. Szabályos leállításkor az API a futó kéréseket még 15 másodpercig kiszolgálja (`stop_grace_period: 20s`).
- **Frissítés:** rolling update replikánként, `start-first` sorrendben, hibás frissítésnél automatikus rollbackkel.

# Telepítés

```bash
cp swarm.env.example swarm.env
scripts/swarm-init.sh        # docker swarm init + a db node címkéje
scripts/create-secrets.sh    # Docker secretek, a jelszavak egyszeri kiírása
scripts/deploy.sh            # docker stack deploy -c stack.yml tandemswarm
```

A `deploy.sh` betölti a `swarm.env` értékeit (stack neve, image-verzió, port, nyilvános URL), lefuttatja a `docker stack deploy --with-registry-auth --prune` parancsot, majd megvárja, amíg minden replika fut és healthy, végül azt is, hogy a belépési ponton át az API válaszoljon (az nginx az API replikáit csak a következő DNS-lekérdezésnél, pár másodperccel később találja meg).

Az éles telepítés egy Raspberry Pi 5-ön fut (Ubuntu 25.10, arm64, Docker 29.1.3), egy node-os swarmként, amely mellett a gépen más, Compose-szal futó alkalmazások is működnek. Mivel a hálózati interfésznek több IPv6-címe van, a swarm inicializálása a LAN IPv4-címmel történt (`ADVERTISE_ADDR=<ip> scripts/swarm-init.sh`). A korábban Compose-szal futó Tandem adatai `pg_dump`/`pg_restore` segítségével kerültek át az új stack adatbázisába (2 projekt, 112 issue, 11 komment, 2 felhasználó, egyezés ellenőrizve); a régi volume és a mentések biztonsági másolatként megmaradtak. A web service publikált portját futás közben nem érdemes módosítani: a Docker ingress terheléselosztója ilyenkor beragadhat, ezért portváltáskor a `web` service-t eltávolítás után újra kell telepíteni.

# Tesztek és eredmények

A kötelező teszteket a `scripts/tests/` scriptjei futtatják a web belépési ponton (`http://127.0.0.1:8080`) keresztül, bejelentkezett felhasználóval. Minden script a teljes kimenetét (parancsok, válaszok, `RESULT: PASS/FAIL`) a `docs/evidence/` mappába írja; az alábbi eredmények az éles telepítésen, a Raspberry Pi-n futott teljes tesztsorból származnak (2026. 12. 10.). Ugyanez a tesztsor korábban egy MacBookon (Docker Desktop) is hibátlanul lefutott.

| # | Teszt | Lépések | Eredmény |
|---|---|---|---|
| 01 | Funkcionális | script: belépés, projekt és issue létrehozása, visszaolvasás; kézzel: projekt és issue létrehozása a webes felületen, oldalfrissítés | PASS – az issue visszajön, a felületen frissítés után is látszik |
| 02 | Skálázás | `docker service scale tandemswarm_api=3`, 30 kérés, vissza 2-re | PASS – 3/3 healthy, a 30 kérésből 10-10-10 jutott a három replikára |
| 03 | Hibatűrés | 5 kérés/s bejelentkezett GET-terhelés alatt `docker kill`, `docker stop`, majd scale 1 → 2 | PASS – a Swarm 13 s, 11 s, illetve 17 s alatt állt vissza 2/2-re; 247 kérésből 0 hibás |
| 04 | Perzisztencia | issue létrehozása, `docker service update --force tandemswarm_db`, visszaolvasás | PASS – új konténer, ugyanaz a `tandemswarm_db-data` volume, az issue megvan |
| 05 | Külső elérés | a `https://tandem.kopa-app.com` címen `/healthz`, a felület és az API | PASS – HTTPS-en `ok`, a felület 200, az API 401-et ad a stack replikájának `x-served-by` fejlécével; kézzel: telefonon, mobilinternetről (5G, wifi nélkül) belépés és a board megnyitása |
| 06 | Session-failover | belépés, a belépést kiszolgáló replika kilövése, utána 20 GET és 1 POST ugyanazzal a cookie-val | PASS – nincs 401 és nincs 5xx, a kéréseket a másik replika szolgálta ki |

A hibatűrési tesztben a lecserélt taskok a `docker service ps` kimenetében `Failed` (kill), illetve `Shutdown` (stop, scale) állapotban, az újak `Running` állapotban látszanak. Az első tesztfuttatás feltárta, hogy egy replika kilövése után az nginx néhány kérésre 502/504-et adott, mert a halott replika címét még a DNS-gyorsítótárában tartotta; a service virtuális IP-jén keresztüli utolsó próbálkozás bevezetése óta a 06-os teszt ismételt futtatásai is hibamentesek.

![Funkcionális teszt a webes felületen: a Swarm Demo projektben felvett SD-1 issue oldalfrissítés után a backlogban](evidence/ui-01-functional-readback.jpg)

![A System oldal a tesztek futása közben: replikaváltások, 0 sikertelen kérés](evidence/ui-system-heartbeat-during-tests.jpg)

A képernyőképek a MacBookon futó tesztsor közben készültek; a második egy végig bejelentkezett böngészőből: a szívverés a replikák kilövésekor átváltott a másik replikára, a sikertelen kérések száma 0 maradt.

<img src="evidence/ui-05-external-mobile.jpg" alt="Külső elérés: a board telefonon, mobilinternetről (5G), a tandem.kopa-app.com címen" width="240">

A harmadik képernyőkép a Raspberry Pi-n futó éles telepítésről készült, telefonról, mobilinternetes kapcsolaton keresztül, tehát a helyi hálózaton kívülről.

# Nyilvános elérés

Az alkalmazás a <https://tandem.kopa-app.com> címen érhető el. A saját domaint egy ingyenes Cloudflare Tunnel köti a swarm node-hoz: a `cloudflared` kimenő kapcsolatot nyit a Cloudflare felé, és a domainre érkező kéréseket a stack publikált 8080-as portjára (ingress routing mesh) továbbítja. A Pi-n a `cloudflared` egy külön Compose-projektben, konténerként fut egy saját bridge hálón; a konténerből a host publikált portja a háló átjáróján érhető el, ezért a tunnel célja `http://172.19.0.1:8080` (a hostra telepített `cloudflared` esetén `http://127.0.0.1:8080`). A tunnel csak kimenő kapcsolatot használ, ezért NAT mögötti gépen (pl. Raspberry Pi) is működik, nem kell portot nyitni, a TLS-tanúsítványt a Cloudflare adja, és az URL állandó. A tunnel beállítása a Cloudflare felületén történik, nem része a repónak. A bemutató után a nyilvános elérés a tunnel leállításával szüntethető meg.

# Ismert korlátozások

- Egyetlen node esetén nincs node-szintű magas rendelkezésre állás; a hibatűrési teszt konténerkiesést bizonyít.
- Az adatbázis egy példányban fut; a kiesése alatt az adatkérések nem szolgálhatók ki (a session megmarad).
- Az adatbázis újraindulása után minden API-replikán az első kérések, amelyek a kapcsolat-poolban maradt, már lezárt kapcsolatot kapják, `500`-as hibát adhatnak (`57P01`); utána a replika magától helyreáll. Az EF Core automatikus újrapróbálkozása nincs bekapcsolva.
- A nyilvános URL csak addig él, amíg a swarm node és a Cloudflare Tunnel fut.
- Linuxon a Swarm ingress csak IPv4-en továbbít: a `localhost` (`::1`) a publikált porton elfogadja a kapcsolatot, de nem válaszol, ezért a hoston a `127.0.0.1:8080` cím használandó.
- A `POSTGRES_PASSWORD_FILE` csak a volume első inicializálásakor hat; a secret cseréje nem változtatja meg a meglévő adatbázis jelszavát.
- Egy replika kilövésének pillanatában már elküldött írás (POST/PUT) hibát adhat; az nginx csak a biztonságosan megismételhető kéréseket küldi újra.
- A CLI-s skálázást a következő `deploy.sh` visszaállítja a `stack.yml` szerinti replikaszámra.
