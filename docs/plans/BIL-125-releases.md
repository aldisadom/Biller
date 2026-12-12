# Plan: tag each Biller and BillerFrontEnd master that passes CI as a version, and deploy any version (BIL-125)

Jira: [BIL-125](https://aldisadom.atlassian.net/browse/BIL-125). Epic: BIL-89 (Billeris). Repos:
Biller and BillerFrontEnd. It changes two repos, so it lives in Biller.

Written on 2026-12-07 from the issue description and the code on master in Biller (@ e2cd600) and
BillerFrontEnd (master @ f6d8fcd); questions answered and the design changed on 2026-12-11; checked
against the code again on 2026-12-12 (both masters unchanged).

## Decided (2026-12-11, rollback by count 2026-12-12)

- **Versions are git tags, nothing is uploaded.** No GitHub release assets, no archive, no download.
  A deploy checks out the tag and compiles on the PC, as `make update` does today. This drops the
  issue's goal that the prod PC no longer compiles.
- **Version format** (the issue's question 1): `YYYY.MM.DD-<short sha>`, the UTC date of the CI run
  and the merge commit's first 7 characters, e.g. `2026.12.07-e2cd600`. It sorts by date and names
  its commit.
- **Going back to an older schema** (the issue's question 2): Liquibase `rollback-count`, with the
  count of changesets added since the old version, not a backup restore and not database tags
  (decision 5).
- **Which API and front-end versions ran together** (the issue's "Record" item): each repo appends
  `<UTC time> <version>` to its own git-ignored `deployed.log`. No shared `versions.env`.
- **Building from source** (the issue's question 3): everything keeps building from source, so
  `docker-compose.yml` and the Dockerfiles stay. CI, BillioIntegrationTest and `_test-stack` don't
  change.

## Goal

- Every master that passes CI gets a git tag in its repo, Biller and BillerFrontEnd.
- `make run VERSION=<tag>` checks out that version and builds and runs it, with its own migrations,
  compose files and Fonts.
- `make update` deploys the newest tagged master.
- `make rollback VERSION=<older tag>` takes the database back to that version's schema and runs it.

## Current state (Biller master @ e2cd600, BillerFrontEnd master @ f6d8fcd)

| Repo | Where | What |
|---|---|---|
| Biller | `makefile` | `run`: `docker compose up -d --build`. `run-local`: the same with `docker-compose.local-contracts.yml`. `update: backup`, then `git reset --hard origin/master`, `git fetch origin`, `git checkout -f master`, `$(MAKE) run`: it resets to the commit fetched the time before, and `checkout -f master` doesn't move `master` to the fetched one. `backup`, `restore` run `scripts/db-*.sh` |
| Biller | `docker-compose.yml` | `liquibase` (`liquibase/liquibase:4.26.0`, container `billio-liquibase`) mounts `./migrations:/liquibase/migrations`; its `command` is `--changeLogFile=/migrations/dbChangeLog.yaml`, `--url=jdbc:postgresql://db:5432/Data`, `--username=postgres`, `--password=postgres`, `update`. `webapi` builds `src/WebAPI/Dockerfile` and starts after `liquibase` completed. Fixed `container_name`s (`billio-*`) |
| Biller | `migrations/` | `dbChangeLog.yaml` (`includeAll` of `/migrations/sql/`), one changeset per file, named `NNN-<what>.sql`; the last is 042 (added in d93072c) |
| Biller | `scripts/db-restore.sh` | After the swap runs `docker start -a billio-liquibase`: the existing container and its `update` |
| Biller | `.github/workflows/CI.yaml` | On push and pull request to master. Top-level `permissions: contents: read`, comment "No job pushes, comments or publishes, so the token only reads." (e2cd600). Jobs `build`, `unit-tests`, `integration-tests` |
| Biller | `.gitignore`, `.dockerignore` | `*.log` (line 94, so `deployed.log` too) and `backup/` are git-ignored. `.dockerignore` has neither, and the source build sends the whole folder as context (`COPY . .`) |
| Biller | `README.md`, `docs/README_lt.md` | "Run": `make update` paragraph with the reset order's "Known problem" and how untracked files get built in or run as changesets. "Test": what CI runs. "Backup and restore": "`make update` takes a backup first" |
| Others | BillioIntegrationTest `ci.yml`, `_test-stack` | Build the API from source. `ci.yml` `up`s Biller's `docker-compose.yml` from Biller's branch with its own branch's name, else master, so it runs the new `liquibase` service only after the merge. `_test-stack` runs Liquibase with its own `docker run` on network `biller-test-net`, against a database with alias `db`, name `Data` and login `postgres`/`postgres`, the compose file's values |
| BillerFrontEnd | `makefile` | `run`, `run-local`, and `update` with the same reset, fetch, checkout order; no backup |
| BillerFrontEnd | `.github/workflows/build.yml` | One job `build`: restore, build, test (Release). On push and pull request to master and `workflow_dispatch`. No `permissions` block: the job gets the repo's default token, which is read-only (row GitHub) |
| BillerFrontEnd | `.gitignore`, `.dockerignore`, `README.md`, `docs/README_lt.md` | `*.log` is git-ignored (line 97); `.dockerignore` as Biller's. README "Run" has the same `make update` paragraph; "Build and test" doesn't mention CI |
| GitHub | Biller, BillerFrontEnd | Public. No tags yet. Default workflow permissions: read. One ruleset each, `master`, on branches only, so nothing restricts tags |

## Design decisions

1. **A `tag` job in each repo's CI, only on a push to master, after the tests.** Biller:
   `needs: [unit-tests, integration-tests]`; BillerFrontEnd: `needs: build` (which runs its tests).
   So only a master that passed gets a version. Both workflows run on a push to master only, so
   `if: github.event_name == 'push'` is enough: a pull request (and BillerFrontEnd's
   `workflow_dispatch`) gets none. It creates a lightweight tag through the API
   (`gh api repos/<repo>/git/refs`), so it needs no checkout. The job alone gets
   `permissions: contents: write`; every other job keeps a read-only token (Biller's top-level
   `permissions`, BillerFrontEnd's repo default). A tag made with `GITHUB_TOKEN` starts no workflow,
   and both workflows run on branch pushes only anyway.
2. **The PC deploys a tag by checking it out.** `make run VERSION=<tag>`: `git fetch --tags origin`,
   `git checkout -f <tag>` (detached HEAD), `docker compose up -d --build`. The version's own
   compose files, migrations, scripts and Fonts run with it. Make has already read the makefile when
   the checkout happens, so the recipe that runs is the one from the version deployed before. That's
   fine while the recipe stays as it is; a change to it takes effect from the deploy after it.
3. **`make update` deploys the newest tag on master:** `backup`, `git fetch --tags origin`, then
   `make run VERSION=$(git describe --tags --abbrev=0 origin/master)`. The reset-order bug goes away
   because nothing is reset any more: the tag names the commit.
4. **Deploy record:** after `up`, `make run VERSION=` appends `<UTC time> <version>` to `deployed.log`
   in the repo root. Both repos' `*.log` line already git-ignores it, so `checkout -f` keeps it.
   `.dockerignore` gets it, so the line added after a deploy doesn't make the next `make run` of
   the same checkout compile again (`COPY . .`).
   `git describe --tags` also shows the running version.
5. **Going back to an older schema: Liquibase `rollback-count`.**
   - `make rollback VERSION=<old>`: `backup`, then `liquibase rollback-count <n>` while the checkout
     is still on the running version, whose migrations hold the `-- rollback` of the newer
     changesets. `n` is the number of changeset files the running version added since `<old>`:
     `git diff --name-only --diff-filter=A <old> HEAD -- migrations/sql | wc -l` (one changeset per
     file, as every changeset so far). Then `make run VERSION=<old>`. With the same schema `n` is 0
     and nothing is rolled back.
   - It works to any older version, also one that was never deployed, and `make run` adds nothing to
     the database. What it gives up: Liquibase doesn't check where the database is; it rolls back
     the last `n` changesets that ran, which is right while the database has the checked-out
     version's schema, as `make run VERSION=` and `make update` leave it.
   - Data entered since the newer version went in stays, except what a rolled-back changeset held
     (042's rollback drops customer prices). `make restore` with the backup it took is the fallback
     when a rollback fails.
   - To run `rollback-count` with `docker compose run --rm liquibase <command>`, the `liquibase`
     service takes its connection from environment variables (`LIQUIBASE_COMMAND_CHANGELOG_FILE`,
     `_URL`, `_USERNAME`, `_PASSWORD`, same values as now), and its `command` becomes just `update`.
     CI, BillioIntegrationTest and `db-restore.sh` still run the same `update`.

## Dependencies

- None blocking. Builds on BIL-84 (backup and restore, Done) and BIL-111 (Prod and Dev settings, Done).
- Commit e2cd600 made CI's token read-only. Step 1 grants `contents: write` to the tag job only
  and rewrites that comment.
- BIL-87 (front-end tests, To Do) may add test jobs to BillerFrontEnd's `build.yml`; each one joins
  the tag job's `needs`.

## Step 1: Biller CI tag job

`.github/workflows/CI.yaml`: the top-level comment becomes "Only the tag job writes (it tags a
master that passed); every other job only reads." New job:

```yaml
  tag:
    name: Tag the version
    # A push runs this workflow for master only. Only a master that passed both test jobs gets a
    # version; a pull request gets none.
    if: github.event_name == 'push'
    needs: [ unit-tests, integration-tests ]
    runs-on: ubuntu-latest
    permissions:
      contents: write
    steps:
      - name: Tag
        env:
          GH_TOKEN: ${{ github.token }}
        run: |
          VERSION="$(date -u +%Y.%m.%d)-${GITHUB_SHA::7}"   # e.g. 2026.12.07-e2cd600
          gh api "repos/$GITHUB_REPOSITORY/git/refs" -f ref="refs/tags/$VERSION" -f sha="$GITHUB_SHA"
          echo "Version $VERSION" >> "$GITHUB_STEP_SUMMARY"
```

## Step 2: Biller compose file, makefile and ignore files

`docker-compose.yml`, service `liquibase` (decision 5):

```yaml
    # Connection in the environment, so make rollback can run rollback-count here
    environment:
      - LIQUIBASE_COMMAND_CHANGELOG_FILE=/migrations/dbChangeLog.yaml
      - LIQUIBASE_COMMAND_URL=jdbc:postgresql://db:5432/Data
      - LIQUIBASE_COMMAND_USERNAME=postgres
      - LIQUIBASE_COMMAND_PASSWORD=postgres
    command: update
```

`makefile` (sketch; `ifdef` lines start without a tab):

```make
# make run: builds and runs this checkout. make run VERSION=<tag>: checks out that version first
# and adds it to deployed.log.
run:
ifdef VERSION
	git fetch --tags origin
	git checkout -f $(VERSION)
	docker compose up -d --build
	echo "$$(date -u '+%F %T') $(VERSION)" >> deployed.log
else
	docker compose up -d --build
endif

# Deploys the newest version (tag) on master
update: backup
	git fetch --tags origin
	v=$$(git describe --tags --abbrev=0 origin/master) && $(MAKE) run VERSION=$$v

# make rollback VERSION=<older tag>: takes a backup, rolls back the changesets added since that
# version with this checkout's migrations (they hold their rollbacks), then runs it.
rollback:
	git fetch --tags origin
	git rev-parse --verify -q "$(VERSION)^{commit}" >/dev/null || { echo "No version '$(VERSION)'"; exit 1; }
	$(MAKE) backup
	docker compose run --rm liquibase rollback-count \
	  $$(git diff --name-only --diff-filter=A $(VERSION) HEAD -- migrations/sql | wc -l)
	$(MAKE) run VERSION=$(VERSION)
```

`run-local`, `backup` and `restore` stay; `.PHONY` gets `rollback`. `.gitignore` stays: its `*.log`
covers `deployed.log`. `.dockerignore`: `deployed.log`, with a comment (written by
`make run VERSION=`, not part of the build).

## Step 3: Biller `README.md` and `docs/README_lt.md`

- **Run:** `docker compose up -d --build` (or `make run`) builds this checkout, as now.
- **New "Versions" subsection under Run:** each master that passes CI gets a tag `<version>`
  (`YYYY.MM.DD-<short sha>`; list them with `git tag` or on GitHub). `make run VERSION=<version>`
  checks it out (changes to tracked files are lost) and builds and runs it; each run adds a line to
  `deployed.log`. `make update` takes a backup and deploys the newest version on master. After a
  merge, wait for master's CI run (its "Tag the version" job): until then `make update` deploys the
  version before. The "Known problem" sentence about the reset order goes. The sentences about
  untracked files under `src/` being built in and untracked changesets being run stay: the PC still
  builds from the checkout.
- **Going back to an older version:** `make rollback VERSION=<old>`. It takes a backup, rolls back
  the changesets added since the old version, and runs the old version. With the same schema it
  rolls back nothing. Data stays, except what a rolled-back changeset held (e.g. 042 drops customer
  prices). Run it from the version that is running (as `make run VERSION=` and `make update` leave
  the checkout). If a rollback fails, `make restore` with the backup it took. Plain `make run VERSION=<old>` to an older
  schema leaves the newer changesets under the old API: don't.
- **Test:** the CI paragraph adds that a passing master run also tags the version.
- **Backup and restore:** the first sentence says `make update` and `make rollback` take a backup
  first.
- `docs/README_lt.md` gets the same changes in Lithuanian, commands and names as in English.

## Step 4: BillerFrontEnd (branch `BIL-125-releases`)

- `.github/workflows/build.yml`: the same `tag` job as Biller's, with `needs: build`. Nothing else
  changes: `build` already gets a read-only token, the repo's default.
- `makefile`: `run VERSION=` and `update` as Biller's, without the Liquibase line, backup and
  `rollback`. Going back is `make run VERSION=<old>`.
- `.dockerignore`: `deployed.log`, as Biller's. `.gitignore` stays (`*.log`).
- `README.md` and `docs/README_lt.md`: the "Versions" subsection of step 3 without the database
  parts, and "Build and test" adds that CI tags each master that passes. To see which API ran with
  a front-end version, compare the times in both repos' `deployed.log`.

## Step 5: Checks before the PRs

No C# changes, so unit tests and coverage stay as on master (the PR steps still run them).

- `CI.yaml` and `build.yml` parse, and the `tag` job is skipped on the PR's own run.
- `docker compose config` shows `liquibase` with the four `LIQUIBASE_COMMAND_*` variables and
  `command: update`. The integration tests in CI (which `up` `docker-compose.yml`) still pass. Don't
  `up` it locally: its fixed `billio-*` container names belong to the user's stack.
- The Liquibase commands on a throwaway database: `test-stack.sh up` (migrates to 042), then the
  image with the compose file's four variables as they are (the test database has the same alias,
  name and login), which also checks that the image's entrypoint passes `rollback-count` on:

  ```sh
  liquibase_test() { docker run --rm --network biller-test-net -v "$PWD/migrations:/liquibase/migrations" \
    -e LIQUIBASE_COMMAND_CHANGELOG_FILE=/migrations/dbChangeLog.yaml \
    -e LIQUIBASE_COMMAND_URL=jdbc:postgresql://db:5432/Data \
    -e LIQUIBASE_COMMAND_USERNAME=postgres -e LIQUIBASE_COMMAND_PASSWORD=postgres \
    liquibase/liquibase:4.26.0 "$@"; }
  ```

  `rollback-count 0` leaves `databasechangelog` ending at 042, `rollback-count 1` leaves it ending at
  041, `update` goes back to 042. Then `test-stack.sh down`.
- The count: `git diff --name-only --diff-filter=A 44b1bb8 HEAD -- migrations/sql | wc -l` prints 1
  (042 came after 44b1bb8), and with `HEAD` in place of `44b1bb8` prints 0.
- `make -n run VERSION=x`, `make -n rollback VERSION=x` and `make -n update` print the expected
  commands (make runs the `$(MAKE)` lines under `-n` too, passing `-n` on, so they only print).
  Not run for real on the user's local stack unless the user asks (`CLAUDE.md`, Commands).

After each merge: master's run has a "Tag the version" job, and `git fetch --tags` shows its tag on
the merge commit.

## Step 6: First deploy on the prod PC (after both merges and their tags)

1. In `Biller`, once by hand: `git fetch origin && git checkout -f master && git reset --hard
   origin/master` (the old `make update` resets before it fetches and would run the old makefile),
   then `make update`. The same in `BillerFrontEnd`.
2. `deployed.log` in both has the version and `git describe --tags` prints it. Swagger and the UI
   answer, and an invoice PDF downloads.

## Out of scope

- GitHub release assets, a container registry and OneDrive storage: the PC compiles each version.
- Pruning old tags or old images on the PC.
- Versions for branches. Re-running a master run that passed: the tag job fails when the tag
  exists, or puts a second tag on the same commit on a later day.
- `make rollback` from a checkout that isn't the running version, or after a changeset file was
  renamed, deleted or given a second changeset: the count is then wrong (decision 5).
- Requests during `make rollback` reach the newer API on the rolled-back schema for the seconds
  until the old version starts.
- A change to the `run` recipe takes effect one deploy late (decision 2).
- One command that deploys both repos, or a check that the API and front-end versions fit together.
- `make update` before the first tag stops with git's "No names found" (review round 1: it used to
  rebuild the checkout as it was). `make rollback` checks the version with `git rev-parse` before
  it takes the backup, so a missing or misspelled `VERSION` stops it.
- Pre-existing: `backup/` isn't in `.dockerignore`, and both READMEs' "Configuration" sections still
  name `LocalDocker` (wrong since BIL-111).

## Order of work

1. [x] This plan, on Biller's branch `BIL-125-releases`.
2. [x] Biller steps 1–3 and BillerFrontEnd step 4, on branches `BIL-125-releases`. Also done: the
   `_add-db-migration` skill's rollback test line drops its connection arguments, which the
   `liquibase` service now has in its environment.
   Step 5 so far (2026-12-12): both workflows parse with the `tag` job after the tests; `make -n`
   prints the expected commands in both repos; `docker compose config` shows the four variables and
   `command: update`; on the test stack, `rollback-count 0` left `databasechangelog` at 42,
   `rollback-count 1` (the `git diff` count from 44b1bb8) at 41, `update` back at 42. Left for the
   PR: CI's integration tests on the new `liquibase` service, and the `tag` job skipped on the PR's run.
   The PRs don't depend on each other.
3. [ ] After both merges and their tag jobs: step 6.
