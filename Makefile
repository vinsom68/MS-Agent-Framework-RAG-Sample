SHELL := /bin/bash

COMPOSE_FILE := docker-compose.qdrant.yml
APP_DIR := DocumentsRagAgent
ENV_FILE := .env.qdrant

.PHONY: qdrant-up qdrant-down qdrant-restart qdrant-ps qdrant-logs qdrant-health run-qdrant

qdrant-up:
	docker compose -f $(COMPOSE_FILE) up -d

qdrant-down:
	docker compose -f $(COMPOSE_FILE) down

qdrant-restart: qdrant-down qdrant-up

qdrant-ps:
	docker compose -f $(COMPOSE_FILE) ps

qdrant-logs:
	docker compose -f $(COMPOSE_FILE) logs -f qdrant

qdrant-health:
	curl -fsS http://localhost:6333/healthz

run-qdrant:
	cd $(APP_DIR) && \
	set -a && \
	. ./$(ENV_FILE) && \
	set +a && \
	dotnet run
