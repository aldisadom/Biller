# Biller

[English](../README.md)

Biller yra sąskaitų išrašymo sistemos serverio dalis: REST API, kuri saugo naudotojus, pardavėjus,
pirkėjus, prekes, sąskaitų serijas ir sąskaitas, ir kuria sąskaitų faktūrų bei atliktų darbų aktų
PDF dokumentus lietuvių ir anglų kalbomis. Sistema turi kelis naudotojus, kurių kiekvienas turi
savo pardavėjus, pirkėjus ir prekes, ir veikia per Docker Compose mažame Linux kompiuteryje.

Šis failas yra [README.md](../README.md) vertimas. Komandos, keliai ir pavadinimai palikti tokie,
kokie yra angliškame faile.

## Keturios repozitorijos

| Repozitorija | Kas tai |
|---|---|
| Biller (ši) | API, duomenų bazės migracijos ir PDF dokumentai |
| [BillerContracts](https://github.com/aldisadom/BillerContracts) | Užklausų ir atsakymų įrašai, išvardijimai (enum) ir tipizuoti HTTP klientai, skelbiami NuGet paketais `BillerContracts` ir `BillerContracts.Clients` |
| [BillerFrontEnd](https://github.com/aldisadom/BillerFrontEnd) | Blazor naudotojo sąsaja. Šią API ji kviečia per `BillerContracts.Clients` |
| [BillioIntegrationTest](https://github.com/aldisadom/BillioIntegrationTest) | Testai, kurie kviečia veikiančią API per HTTP |

Užklausos ar atsakymo pakeitimas pirmiausia daromas BillerContracts. Kitas repozitorijas jis pasiekia
tada, kai paskelbiama nauja paketo versija ir kiekvienoje repozitorijoje atnaujinama paketo nuoroda.

## Ko reikia

- [.NET 10 SDK](https://dotnet.microsoft.com/download)
- [Docker](https://www.docker.com/get-started) su Docker Compose
- Padengimo ataskaitai: `dotnet tool install -g dotnet-reportgenerator-globaltool`

## Paleidimas

Pirmiausia sukurkite `.env` (žr. „Paslaptys“ žemiau); trūkstant rakto Compose sustoja ir jį įvardija.

```sh
docker compose up -d --build    # or: make run
```

| Konteineris | Kas | Kur |
|---|---|---|
| `billio-webapi` | API | http://localhost:8090, Swagger: http://localhost:8090/swagger |
| `billio-db` | PostgreSQL 16, duomenų bazė `Data` | localhost:5437 |
| `billio-liquibase` | Pritaiko migracijas ir sustoja | |
| `billio-pgadmin4` | pgAdmin | http://localhost:8888 |

`make update` skirta kompiuteriui, kuriame sistema įdiegta: ji padaro atsarginę kopiją, tada
įdiegia naujausią `master` versiją (žr. toliau).

API, duomenų bazė, pgAdmin ir Liquibase savo prievadus skelbia tik `127.0.0.1`: jie atsako pačiame
kompiuteryje, o ne jo tinkle.

### Paslaptys

Duomenų bazės slaptažodis, pgAdmin slaptažodis ir slaptažodžių „pipirai“ (pepper) yra faile `.env`,
kurio git neseka; niekada ne pačiame git. Nukopijuokite `.env.example` ir kiekvienam slaptažodžiui
nurodykite reikšmę: `openssl rand -hex 24` (tik šešioliktainiai simboliai, nes duomenų bazės
slaptažodis patenka į prisijungimo eilutę). `BILLER_PEPPER` turi likti tokia pati, su kuria sukurti
išsaugoti naudotojų slaptažodžiai: ją pakeitus visi išsaugoti slaptažodžiai nebetinka. Naujame
diegime ji sugeneruojama taip pat. Diegimas, kuriame jau yra naudotojų, išlaiko veikiančios versijos
„pipirus“: `Pepper` reikšmę po `PasswordEncryption` iš
`git show <ta versija>:src/WebAPI/appsettings.Prod.json`.

Jau esanti duomenų bazė išlaiko slaptažodį, su kuriuo buvo sukurta. Norėdami jį pakeisti (vieną kartą,
kompiuteryje, iškart sukūrę `.env`, tada įdiekite su `make update`):

```sh
set -a; . ./.env; set +a
docker exec -i billio-db psql -U postgres -v "pw=$BILLER_DB_PASSWORD" <<< "ALTER USER postgres PASSWORD :'pw'"
```

API senus ryšius laiko, kol bus sukurtas iš naujo, todėl įdiekite iškart.

### Versijos

Kiekviena `master` būsena, su kuria CI praeina, gauna git žymą (tag) – savo versiją:
`YYYY.MM.DD-<trumpas sha>`, pvz., `2026.12.07-e2cd600` (sąrašas: `git tag` arba GitHub). Po sujungimo
(merge) palaukite, kol baigsis master CI paleidimas (jo darbas „Tag the version“): iki tol
`make update` įdiegia ankstesnę versiją.

```sh
make run VERSION=<version>         # check out that version, build and start it
make update                        # backup, then make run VERSION=<newest version on master>
make rollback VERSION=<older one>  # backup, roll the database back, then make run VERSION=<older one>
```

`make run VERSION=<versija>` atsisiunčia žymas, persijungia į tą versiją (sekamų failų pakeitimai
prarandami, kaip ir failas, kurio git neseka, jei jo kelią ta versija seka), ją sukompiliuoja ir
paleidžia, o į `deployed.log` įrašo eilutę `<UTC laikas> <versija>`. Darbinė kopija lieka toje
žymoje. Kiti failai, kurių git neseka, lieka. Toks failas projekte aplanke `src/` įtraukiamas į API
(pvz., `.cs` failas sukompiliuojamas), nebent `.dockerignore` jį praleidžia (`bin/`, `obj/` ir kt.).
Pakeitimų rinkinio (changeset) failas, kurio git neseka, aplanke `migrations/sql/` (`.sql`,
`.yaml`, `.yml`, `.xml` ar `.json`) paleidžiamas duomenų bazėje, todėl jo ten nepalikite. Make
perskaito makefile prieš persijungdama į versiją, todėl makefile pakeitimas įsigalioja nuo
diegimo, einančio po to, kuris jį atneša.

Norėdami grįžti į senesnę versiją, paleiskite `make rollback VERSION=<senesnė>` iš veikiančios
versijos. Ji padaro atsarginę kopiją, atšaukia pakeitimų rinkinius, pridėtus po senesnės versijos
(`liquibase rollback-count` su veikiančios versijos migracijomis, kuriose yra jų atšaukimai), tada
paleidžia senesnę versiją. Jei schema ta pati, nieko neatšaukia. Duomenys lieka, išskyrus tai, ką
laikė atšauktas rinkinys (042 atšaukimas ištrina pirkėjų kainas). Jei atšaukti nepavyksta,
`make restore` atkurkite jos padarytą atsarginę kopiją. Į senesnę schemą negrįžkite paprastu
`make run VERSION=`: naujesni rinkiniai liktų po senuoju API. Versija iš laikų prieš `.env`
(žr. „Paslaptys“ aukščiau) savo duomenų bazės slaptažodį turi savo `docker-compose.yml`. Prieš
grįždami į tokią, `.env` faile `BILLER_DB_PASSWORD` nustatykite į tą slaptažodį ir paleiskite abi
„Paslapčių“ komandas, tada iškart `make rollback`: jos atšaukimo žingsnis skaito `.env`, o senesnė
versija naudoja savąjį.

### Vietinis BillerContracts

Norėdami dirbti su dar nepaskelbtais kontraktais, laikykite `BillerContracts` kopiją šalia šios
(`../BillerContracts`) ir šios repozitorijos šaknyje sukurkite tuščią failą `.local-contracts` (git
jo neseka). Tada Visual Studio, `dotnet build` ir `dotnet test`, testų scenarijai ir laikinas testų
stekas kompiliuoja su `../BillerContracts`, o ne su NuGet paketu. Konteinerius paleiskite su
`make run-local` (`docker compose -f docker-compose.yml -f docker-compose.local-contracts.yml up -d --build`).
Ištrynus `.local-contracts`, vėl naudojamas paketas. `make run`, `make update` ir CI visada naudoja
paketą, todėl šaka ten kompiliuojasi tik tada, kai jos BillerContracts versija paskelbta.

## Testavimas

```sh
bash .claude/skills/_test-coverage/scripts/run-coverage.sh    # unit tests and the coverage report
bash .claude/skills/_test-coverage/scripts/build.sh           # build only
```

Abi komandos kompiliuoja Release konfigūraciją, kaip ir CI. Padengimo ataskaita įrašoma į
`coveragereport/`.

Integraciniai testai yra BillioIntegrationTest repozitorijoje ir per API ištrina visus duomenis,
todėl jie leidžiami su laikinu rinkiniu, niekada su aukščiau išvardytais konteineriais.
`run-integration.sh` testus ima iš BillioIntegrationTest darbinės kopijos šalia šios
(`../BillioIntegrationTest`) arba iš aplanko, nurodyto su `--repo`:

```sh
bash .claude/skills/_test-stack/scripts/test-stack.sh up
bash .claude/skills/_test-stack/scripts/run-integration.sh
bash .claude/skills/_test-stack/scripts/test-stack.sh down
```

CI (`.github/workflows/CI.yaml`) sukompiliuoja projektą, tada lygiagrečiai paleidžia du darbus:
modulinius testus, kurie nutrūksta, jei padengimas nukrenta žemiau nustatytų minimumų, ir
integracinius testus iš BillioIntegrationTest šakos, kurios pavadinimas toks pat kaip šios šakos, o jei
tokios nėra, iš jos master. Master šakoje paleidimas, kuriame abu praeina, dar ir pažymi versiją
(Versijos).

## Konfigūracija

Docker Compose paleidžia API kaip `Prod`, todėl nustatymai imami iš `src/WebAPI/appsettings.json` ir
`src/WebAPI/appsettings.Prod.json`. CI (`BILLER_ENVIRONMENT=Dev`) ir laikinas testų stekas API paleidžia
kaip `Dev`, su `src/WebAPI/appsettings.Dev.json` vietoj jo:

- `ConnectionStrings:PostgreConnection`: duomenų bazė. Compose ją nustato iš `.env`.
- `FontSettings`: PDF dokumentų šriftų failai, kiekvienas tik su `Path`. Compose prijungia `./Fonts`
  kaip `/Fonts`. API nepasileidžia, jei skiltyje nėra nė vieno šrifto, jei failo nėra arba jis nėra
  nuskaitomas šriftas, jei nė viename nėra dokumentų šrifto šeimos (Calibri) arba jei ne visuose yra
  A-Z, a-z ir 0-9. Failai taip pat lemia, kokį tekstą galima išsaugoti: užklausa su simboliu, kurio
  nėra kiekviename nurodytame faile (jaustukas, kinų rašmuo), arba su valdymo simboliu, išskyrus
  eilutės lūžį, atmetama su 400 „Validation failure“, o pranešime nurodomas tas simbolis. Tai taikoma
  visiems tekstiniams laukams, su kuriais išsaugomas naudotojas, pirkėjas, pardavėjas, prekė ar
  serija (išskyrus slaptažodį), ir sąskaitos bei jos eilučių komentarams.
- `PasswordEncryption:Pepper`: įmaišoma į slaptažodžių maišos reikšmes. Ją pakeitus visi išsaugoti
  slaptažodžiai nebetinka. Compose ją nustato iš `.env`.
- `Serilog`: žurnalai.

Prievadai ir duomenų bazės pavadinimas yra `docker-compose.yml`, slaptažodžiai `.env`.

Sąskaitos, kurių apmokėjimo terminas praėjo, tampa pradelstomis paleidžiant API ir kasdien 03:00 UTC.
Redaguota sąskaita vėl tampa sukurta (Created), išskyrus apmokėtą (Payed).

## Kur kas yra

- `src/WebAPI`: kontroleriai, Swagger pavyzdžiai, tarpinė programinė įranga (middleware), foninės užduotys.
- `src/Validators`: užklausų tikrintuvai.
- `src/Application`: servisai, modeliai, atvaizdavimo metodai, PDF dokumentai, sumos žodžiais.
- `src/Domain`: esybės, repozitorijų sąsajos, išimtys.
- `src/Infrastructure`: Dapper repozitorijos, duomenų bazės ir PDF generatoriaus registravimas.
- `tests/xUnitTests`: moduliniai testai tuose pačiuose aplankuose kaip `src`.
- `migrations/sql`: Liquibase pakeitimų rinkiniai (changeset).
- `docs/plans`: po vieną planą kiekvienai Jira užduočiai.
- [docs/api-restrictions.md](api-restrictions.md): ką API atmeta dėl išsaugotų duomenų ar pačios Biller taisyklių (angliškai).

Susitarimai ir peržiūros taisyklės yra [CLAUDE.md](../CLAUDE.md) ir [REVIEW.md](../REVIEW.md)
failuose, paketų apribojimai – [package-limits.md](package-limits.md).

## Migracijos

Schemą valdo Liquibase. Kiekvienas `.sql` failas aplanke `migrations/sql/` yra pakeitimų rinkinys:
`migrations/dbChangeLog.yaml` įtraukia visą aplanką, o `billio-liquibase` konteineris kaskart
paleidžiant rinkinį pritaiko failus pagal failų pavadinimų tvarką (skaičių pavadinimo pradžioje).
Su `docker compose up` (ir `make run`) `billio-webapi` paleidžiamas tik tada, kai duomenų bazė
priima prisijungimus ir visos migracijos pavyko: jei kuri nors nepavyksta, `up` baigiasi klaida, API
nepaleidžiamas, o `docker compose logs liquibase` parodo priežastį. Pats Docker Liquibase nelaukia:
perkrovus kompiuterį jis `billio-webapi` paleidžia savaime, todėl nepavykusią migraciją sutaisykite
prieš perkraudami kompiuterį. Pakeitimų rinkinys, kuris jau yra master šakoje, niekada neredaguojamas; klaida taisoma nauju
rinkiniu. Naujas rinkinys turi `-- rollback` eilutę. Keturi seni rinkiniai (023, 024, 026 ir 027)
jos neturi, todėl atšaukti pakeitimų toliau jų negalima.

## Atsarginė kopija ir atkūrimas

`make update` ir `make rollback` pirmiausia padaro atsarginę kopiją ir sustoja, jei tai nepavyksta.
Prieš bet kokį kitą pakeitimą, kuris liečia duomenis, pavyzdžiui, prieš diegdami migraciją rankomis,
patys paleiskite `make backup`.

```sh
make backup     # saves backup/billio-YYYYMMDD-HHMMSS.dump (UTC), keeps the newest 14
make restore    # lists the backups in backup/, asks which one, then restores it into Data
```

Atkuriama pirmiausia į laikiną duomenų bazę, todėl sugadinta kopija palieka `Data` tokią, kokia
buvo. Tik kai tai pavyksta, sustabdomas `webapi`, dabartinė `Data` išsaugoma į
`backup/billio-YYYYMMDD-HHMMSS-before-restore.dump` (kad ne to failo pasirinkimą būtų galima
atšaukti), atkurta duomenų bazė įstatoma į jos vietą, paleidžiamas Liquibase ir vėl paleidžiamas
`webapi`. Jei Liquibase nepavyksta, `webapi` lieka sustabdytas. Atsarginėje kopijoje yra ir
Liquibase lentelė `databasechangelog`, todėl atkūrus senesnę kopiją pritaikomos tik naujesnės
migracijos.

**Patikrinti atsarginę kopiją** neliečiant veikiančios duomenų bazės: atkurkite ją į bandomąją
duomenų bazę, palyginkite eilučių skaičius su veikiančios bazės ir bandomąją ištrinkite:

```sh
docker exec billio-db psql -U postgres -d postgres -c "CREATE DATABASE \"Data_restore_test\" TEMPLATE template0;"
docker exec -i billio-db pg_restore -U postgres -d Data_restore_test --no-owner --exit-on-error < backup/billio-....dump
docker exec billio-db psql -U postgres -d Data_restore_test -c "SELECT count(*) FROM invoices;"
docker exec billio-db psql -U postgres -d Data -c "SELECT count(*) FROM invoices;"
docker exec billio-db psql -U postgres -d postgres -c "DROP DATABASE \"Data_restore_test\";"
```

**Be scenarijų:**

```sh
# backup
docker exec billio-db pg_dump -U postgres -d Data -Fc > backup/billio.dump

# restore: into a temp database first; go on only if pg_restore succeeds
docker exec billio-db psql -U postgres -d postgres -c "DROP DATABASE IF EXISTS \"Data_restore_tmp\" WITH (FORCE);"
docker exec billio-db psql -U postgres -d postgres -c "CREATE DATABASE \"Data_restore_tmp\" TEMPLATE template0;"
docker exec -i billio-db pg_restore -U postgres -d Data_restore_tmp --no-owner --exit-on-error < backup/billio.dump
docker stop billio-webapi
# back up the current Data; go on only if both commands succeed
undo=backup/billio-$(date -u +%Y%m%d-%H%M%S)-before-restore.dump
docker exec billio-db pg_dump -U postgres -d Data -Fc > "$undo"
docker exec -i billio-db pg_restore --list < "$undo" | grep -m1 "TABLE DATA"
# swap, migrate, and drop the old database only once Liquibase succeeded
docker exec billio-db psql -U postgres -d postgres -c "SELECT pg_terminate_backend(pid) FROM pg_stat_activity WHERE datname = 'Data'; ALTER DATABASE \"Data\" RENAME TO \"Data_restore_old\"; ALTER DATABASE \"Data_restore_tmp\" RENAME TO \"Data\";"
docker start -a billio-liquibase
docker exec billio-db psql -U postgres -d postgres -c "DROP DATABASE \"Data_restore_old\" WITH (FORCE);"
docker start billio-webapi
```

Atsarginių kopijų kopiją laikykite ne tame kompiuteryje (USB laikmenoje ar debesies aplanke).
Kopija tame pačiame diske neišgyvena disko gedimo.

## Licencija

MIT, žr. [LICENSE.txt](../LICENSE.txt).
