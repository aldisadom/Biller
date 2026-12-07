.PHONY: run run-local update backup restore

run:
	docker compose up -d --build

# The API built against the ../BillerContracts checkout instead of the NuGet package
run-local:
	docker compose -f docker-compose.yml -f docker-compose.local-contracts.yml up -d --build

update: backup
	git reset --hard origin/master
	git fetch origin
	git checkout -f master
	$(MAKE) run

backup:
	bash scripts/db-backup.sh

restore:
	bash scripts/db-restore.sh
