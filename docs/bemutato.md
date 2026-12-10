# A bemutató forgatókönyve

Időtartam: kb. 10 perc. A parancsok a repó gyökeréből futnak, a manager node-on. A stack neve `tandemswarm`.

## Előkészítés a bemutató előtt

1. A stack fusson (`scripts/deploy.sh`), és a Cloudflare Tunnel is legyen aktív.
2. A nyilvános URL ellenőrzése: `curl -sI https://tandem.kopa-app.com/api/auth/me` → `401` és `x-served-by: tandemswarm_api.N`.
3. Demóadat (ha még nincs): `TANDEM_TEST_EMAIL=admin@example.com TANDEM_TEST_PASSWORD=… scripts/seed-demo.sh`.
4. Egy külön terminálban élő nézet: `scripts/demo.sh watch`.
5. Az oktatói belépés (`oktato@example.com` és a `create-secrets.sh` által kiírt jelszó) kéznél legyen; a jelszó nincs a repóban.

## 1. Repó és konfiguráció (2 perc)

- A README architektúraábrája: Cloudflare Tunnel (`tandem.kopa-app.com`) → `web` ×2 → `api` ×2 → `db` ×1.
- A [stack.yml](../stack.yml) lényeges részei:
  - két overlay háló, a `backend` `internal: true`;
  - csak a `web` publikál portot (ingress, 8080);
  - Docker secretek `external: true`-val, az API-ban fájlnévként konfigurációs kulcs (`Database__Password`);
  - healthcheck mindhárom service-en, az API-é a függőség nélküli `/health/live`;
  - `update_config`: start-first + rollback az állapotmentes service-eken, stop-first az adatbázison;
  - `placement`: az adatbázis a címkézett node-hoz kötve, mert a volume ott van.

## 2. A Swarm állapota (1 perc)

```bash
docker node ls
docker stack services tandemswarm
docker stack ps tandemswarm --filter desired-state=running
```

## 3. Az alkalmazás az oktató eszközén (2 perc)

1. Az oktató a saját telefonján vagy gépén megnyitja a <https://tandem.kopa-app.com> címet, és belép `oktato@example.com`-mal.
2. Létrehoz egy issue-t (Board vagy Backlog → új issue), majd frissíti az oldalt: az issue megvan.
3. A **System** oldalon látszik, melyik web- és api-replika szolgálja ki, a szívverés 2 másodpercenként frissül, a hibaszámláló 0.

## 4. Hibatűrés: replika leállítása használat közben (2 perc)

Az oktató közben tovább kattintgat (board, issue megnyitása, mozgatás).

```bash
scripts/demo.sh kill-api      # SIGKILL egy api konténerre
scripts/demo.sh status        # a Swarm már indítja a pótlást
scripts/demo.sh stop-api      # szabályos leállítás (SIGTERM)
scripts/demo.sh scale-api 1   # tartósan egy replika
scripts/demo.sh scale-api 2
scripts/demo.sh kill-web      # ugyanez a web service-szel
```

Elvárt eredmény: a System oldalon a szívverés átvált a másik replikára (megjelenik a váltások listájában), a hibaszámláló 0 marad, az oktató bejelentkezve marad. A `docker service ps tandemswarm_api` kimenetében a régi task `Failed` vagy `Shutdown`, az új `Running`.

## 5. Skálázás (1 perc)

```bash
docker service scale tandemswarm_api=3
docker service ps tandemswarm_api
```

A System oldal „Load balancing test” gombja 20 kérést küld: a táblázatban mindhárom api-replika megjelenik. Utána: `docker service scale tandemswarm_api=2`.

## 6. Perzisztencia (1 perc)

```bash
docker service update --force tandemswarm_db
docker ps --filter label=com.docker.swarm.service.name=tandemswarm_db
```

Új konténer-azonosító, ugyanaz a `tandemswarm_db-data` volume; az oktató által létrehozott issue frissítés után is megvan (az adatbázis újraindulása alatt pár másodpercig az adatkérések várnak vagy hibát adnak, a session megmarad).

## Várható kérdések

- **Hol vannak a titkok?** A Swarm Raft-naplójában titkosítva, a konténerben a `/run/secrets` alatt memóriában (tmpfs) lévő fájlként; környezeti változóban és a repóban nincsenek.
- **Miért stop-first az adatbázis?** Két PostgreSQL-folyamat soha nem használhatja egyszerre ugyanazt az adatkönyvtárat.
- **Miért liveness a healthcheck?** Ha az adatbázisra is ellenőrizne, egy adatbázis-újraindítás az összes API-replikát újraindíttatná.
- **VIP vagy task IP?** A Swarm a service nevére virtuális IP-t ad (IPVS terheléselosztás). Az nginx itt a `tasks.api` nevet használja, ami a replikák saját IP-it adja, így egy kiesett replika helyett a következőt próbálhatja.
- **Ingress routing mesh:** a publikált 8080-as port a swarm minden node-ján él, és bármelyik web-replikára továbbít.
- **Miért nem a `latest`?** A stack rögzített verziójú image-ekből települ; a `stack deploy` a taget digestre oldja, így minden replika ugyanazt az image-et futtatja.

- **Hogyan érhető el kívülről?** Egy Cloudflare Tunnel kimenő kapcsolattal köti a `tandem.kopa-app.com` domaint a node publikált 8080-as portjához; a routeren nincs nyitott port, a TLS-t a Cloudflare adja.

## A bemutató után

A nyilvános elérés a Cloudflare Tunnel leállításával szüntethető meg, ha már nincs rá szükség.
