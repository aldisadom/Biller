# Plan: tag each Biller and BillerFrontEnd master that passes CI as a version, and deploy any version (BIL-125)

Jira: [BIL-125](https://aldisadom.atlassian.net/browse/BIL-125). Epic: BIL-89 (Billeris). Repos:
Biller and BillerFrontEnd. It changes two repos, so it lives in Biller.

Written on 2026-12-07 from the issue description and the code on master in Biller (@ e2cd600) and
BillerFrontEnd (master @ f6d8fcd); questions answered and the design changed on 2026-12-11.

## Decided (2026-12-11)

- **Versions are git tags, nothing is uploaded.** No GitHub release assets, no archive, no download.
  A deploy checks out the tag and compiles on the PC, as `make update` does today. This drops the
  issue's goal that the prod PC no longer compiles.
- **Version format** (the issue's question 1): `YYYY.MM.DD-<short sha>`, the UTC date of the CI run
  and the merge commit's first 7 characters, e.g. `2026.12.07-e2cd600`. It sorts by date and names
  its commit.
- **Going back to an older schema** (the issue's question 2): Liquibase tags and `rollback`, not a
  backup restore (decision 5).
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
| Biller | `.gitignore`, `.dockerignore` | `backup/` is git-ignored. The source build sends the whole folder as context (`COPY . .`) |
| Biller | `README.md`, `docs/README_lt.md` | "Run": `make update` paragraph with the reset order's "Known problem" and how untracked files get built in or run as changesets. "Test": what CI runs |
| Others | BillioIntegrationTest `ci.yml`, `_test-stack` | Build the API from source; `_test-stack` runs Liquibase with its own `docker run` |
| BillerFrontEnd | `makefile` | `run`, `run-local`, and `update` with the same reset, fetch, checkout order; no backup |
| BillerFrontEnd | `.github/workflows/build.yml` | One job `build`: restore, build, test (Release). On push and pull request to master and `workflow_dispatch`. No `permissions` block |
| BillerFrontEnd | `.gitignore`, `.dockerignore`, `README.md`, `docs/README_lt.md` | README "Run" has the same `make update` paragraph |
| GitHub | Biller, BillerFrontEnd | Public. No tags yet |

## Design decisions

1. **A `tag` job in each repo's CI, only on a push to master, after the tests.** Biller:
   `needs: [unit-tests, integration-tests]`; BillerFrontEnd: `needs: build` (which runs its tests).
   So only a master that passed gets a version, and a pull request gets none. It creates a
   lightweight tag through the API (`gh api repos/<repo>/git/refs`), so it needs no checkout. The job
   alone gets `permissions: contents: write`; every other job keeps a read-only token. A tag made with
   `GITHUB_TOKEN` starts no workflow, and both workflows run on branch pushes only anyway.
2. **The PC deploys a tag by checking it out.** `make run VERSION=<tag>`: `git fetch --tags origin`,
   `git checkout -f <tag>` (detached HEAD), `docker compose up -d --build`. The version's own
   compose files, migrations, scripts and Fonts run with it. Make has already read the makefile when
   the checkout happens, so the recipe that runs is the one from the version deployed before. That's
   fine while the recipe stays as it is; a change to it takes effect from the deploy after it.
3. **`make update` deploys the newest tag on master:** `backup`, `git fetch --tags origin`, then
   `make run VERSION=$(git describe --tags --abbrev=0 origin/master)`. The reset-order bug goes away
   because nothing is reset any more: the tag names the commit.
4. **Deploy record:** after `up`, `make run VERSION=` appends `<UTC time> <version>` to `deployed.log`
   in the repo root, which is git-ignored (so `checkout -f` keeps it) and docker-ignored.
   `git describe --tags` also shows the running version.
5. **Going back to an older schema: Liquibase tags and `rollback`.**
   - After `up`, `make run VERSION=` runs `liquibase tag --tag=<n>`, where `n` is the version's last
     changeset number (`042`, from the last file name in `migrations/sql`). It uses the number and
     not the version because Liquibase puts the tag on the newest `databasechangelog` row and replaces
     the tag already there. Two versions with the same schema would overwrite each other's version
     tags, but they write the same number.
   - `make rollback VERSION=<old>`: `backup`, then `liquibase rollback --tag=<old's n>` while the
     checkout is still on the running version, whose migrations hold the `-- rollback` of the newer
     changesets. `<old's n>` comes from `git ls-tree --name-only <old> migrations/sql/`. Then
     `make run VERSION=<old>`. Data entered since the newer version went in stays, except what a
     rolled-back changeset held (042's rollback drops customer prices). `make restore` with the backup
     it took is the fallback when a rollback fails. With the same schema the rollback does nothing.
   - To run `tag` and `rollback` with `docker compose run --rm liquibase <command>`, the
     `liquibase` service takes its connection from environment variables
     (`LIQUIBASE_COMMAND_CHANGELOG_FILE`, `_URL`, `_USERNAME`, `_PASSWORD`, same values as now), and
     its `command` becomes just `update`. CI, BillioIntegrationTest and `db-restore.sh` still run the
     same `update`.

## Dependencies

- None blocking. Builds on BIL-84 (backup and restore, Done) and BIL-111 (Prod and Dev settings, Done).
- Commit e2cd600 made CI's token read-only. Step 1 grants `contents: write` to the tag job only
  and rewrites that comment.

## Step 1: Biller CI tag job

`.github/workflows/CI.yaml`: the top-level comment becomes "Only the tag job writes (it tags a
master that passed); every other job only reads." New job:

```yaml
  tag:
    name: Tag the version
    # Only a master that passed both test jobs; a pull request gets no version
    if: github.event_name == 'push' && github.ref == 'refs/heads/master'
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
    # Connection in the environment, so make run and make rollback can run tag and rollback here
    environment:
      - LIQUIBASE_COMMAND_CHANGELOG_FILE=/migrations/dbChangeLog.yaml
      - LIQUIBASE_COMMAND_URL=jdbc:postgresql://db:5432/Data
      - LIQUIBASE_COMMAND_USERNAME=postgres
      - LIQUIBASE_COMMAND_PASSWORD=postgres
    command: update
```

`makefile` (sketch; `ifdef` lines start without a tab):

```make
# make run: builds and runs this checkout. make run VERSION=<tag>: checks out that version first,
# tags the database with its last changeset (for make rollback) and adds the version to deployed.log.
run:
ifdef VERSION
	git fetch --tags origin
	git checkout -f $(VERSION)
	docker compose up -d --build
	docker compose run --rm liquibase tag --tag=$$(ls migrations/sql | tail -1 | cut -d- -f1)
	echo "$$(date -u '+%F %T') $(VERSION)" >> deployed.log
else
	docker compose up -d --build
endif

# Deploys the newest version (tag) on master
update: backup
	git fetch --tags origin
	$(MAKE) run VERSION=$$(git describe --tags --abbrev=0 origin/master)

# make rollback VERSION=<older tag>: takes a backup, rolls the database back to that version's last
# changeset with this checkout's migrations (they hold the newer changesets' rollbacks), then runs it.
rollback: backup
	git fetch --tags origin
	docker compose run --rm liquibase rollback --tag=$$(git ls-tree --name-only $(VERSION) migrations/sql/ \
	  | tail -1 | cut -d/ -f3 | cut -d- -f1)
	$(MAKE) run VERSION=$(VERSION)
```

`run-local`, `backup` and `restore` stay; `.PHONY` gets `rollback`. `.gitignore`: `deployed.log`
(comment: versions make run VERSION= deployed). `.dockerignore`: `deployed.log`.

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
- **Going back to an older version:** `make rollback VERSION=<old>`. It takes a backup, rolls the
  database back to the old version's last changeset, and runs the old version. With the same schema
  the rollback does nothing. Data stays, except what a rolled-back changeset held (e.g. 042 drops
  customer prices). Only versions deployed with `make run VERSION=` (or `make update`) tagged the
  database, so it can't go back past the first one. If a rollback fails, `make restore` with the
  backup it took. Plain `make run VERSION=<old>` to an older schema leaves the newer changesets
  under the old API: don't.
- **Test:** the CI paragraph adds that a passing master run also tags the version.
- `docs/README_lt.md` gets the same changes in Lithuanian, commands and names as in English.

## Step 4: BillerFrontEnd (branch `BIL-125-releases`)

- `.github/workflows/build.yml`: the same `tag` job as Biller's, with `needs: build`. The `build` job
  gets `permissions: contents: read` (the workflow has no `permissions` block now, so it gets the
  repo's default token).
- `makefile`: `run VERSION=` and `update` as Biller's, without the Liquibase line, backup and
  `rollback`. Going back is `make run VERSION=<old>`.
- `.gitignore` and `.dockerignore`: `deployed.log`.
- `README.md` and `docs/README_lt.md`: the "Versions" subsection of step 3 without the database
  parts. To see which API ran with a front-end version, compare the times in both repos'
  `deployed.log`.

## Step 5: Checks before the PRs

No C# changes, so unit tests and coverage stay as on master (the PR steps still run them).

- `CI.yaml` and `build.yml` parse, and the `tag` job is skipped on the PR's own run.
- `docker compose config` shows `liquibase` with the four `LIQUIBASE_COMMAND_*` variables and
  `command: update`. The integration tests in CI (which `up` `docker-compose.yml`) still pass. Don't
  `up` it locally: its fixed `billio-*` container names belong to the user's stack.
- The Liquibase commands on a throwaway database: `test-stack.sh up` (migrates to 042), then the
  `liquibase/liquibase:4.26.0` image on the test stack's network with the branch's `migrations`
  mounted and the four `LIQUIBASE_COMMAND_*` variables pointing at the test database:
  `rollback-count 1`, `tag --tag=041`, `update`, `tag --tag=042`, `tag --tag=042` again (no error),
  `rollback --tag=041` leaves `databasechangelog` ending at 041 with tag `041`, `update` goes back to
  042. Then `test-stack.sh down`.
- `make -n run VERSION=x`, `make -n rollback VERSION=x` and `make -n update` print the expected
  commands. Not run for real on the user's local stack unless the user asks (`CLAUDE.md`, Commands).

After each merge: master's run has a "Tag the version" job, and `git fetch --tags` shows its tag on
the merge commit.

## Step 6: First deploy on the prod PC (after both merges and their tags)

1. In `Biller`, once by hand: `git fetch origin && git checkout -f master && git reset --hard
   origin/master` (the old `make update` resets before it fetches and would run the old makefile),
   then `make update`. The same in `BillerFrontEnd`.
2. `deployed.log` in both has the version and `git describe --tags` prints it. The newest
   `databasechangelog` row has tag `042` (or the newest changeset). Swagger and the UI answer, and an
   invoice PDF downloads.

## Out of scope

- GitHub release assets, a container registry and OneDrive storage: the PC compiles each version.
- Pruning old tags or old images on the PC.
- Versions for branches. Re-running a master CI run fails in the tag job (the tag exists).
- Rolling back past the first version deployed with `make run VERSION=` (no database tag).
- A change to the `run` recipe takes effect one deploy late (decision 2).
- One command that deploys both repos, or a check that the API and front-end versions fit together.
- `make update` before the first tag fails at `git describe` ("No names found").
- Pre-existing: `backup/` isn't in `.dockerignore`, and both READMEs' "Configuration" sections still
  name `LocalDocker` (wrong since BIL-111).

## Order of work

1. This plan, on Biller's branch `BIL-125-releases`.
2. Biller steps 1–3 and BillerFrontEnd step 4, on branches `BIL-125-releases`; step 5 before each PR.
   The PRs don't depend on each other.
3. After both merges and their tag jobs: step 6.
