.PHONY: run run-local update rollback backup restore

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

# The API built against the ../BillerContracts checkout instead of the NuGet package
run-local:
	docker compose -f docker-compose.yml -f docker-compose.local-contracts.yml up -d --build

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

backup:
	bash scripts/db-backup.sh

restore:
	bash scripts/db-restore.sh
