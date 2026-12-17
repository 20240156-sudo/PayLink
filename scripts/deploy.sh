#!/usr/bin/env bash
# Deploys IMAGE_TAG; if the health check fails, goes back to the last good tag.
set -euo pipefail

STATE="$HOME/.paylink-last-good"
compose() { docker compose -p paylink "$@"; }

healthy() {
  curl -fsS http://localhost:5087/health && curl -fsS http://localhost:5087/health/rabbitmq
}

compose build
if compose up -d --no-build --wait --wait-timeout 180 && healthy; then
  echo "$IMAGE_TAG" > "$STATE"
  echo "Deployed $IMAGE_TAG"
  exit 0
fi

compose logs --tail 50 api
if [[ -f "$STATE" ]]; then
  previous="$(cat "$STATE")"
  echo "Health check failed, rolling back to $previous"
  IMAGE_TAG="$previous" compose up -d --no-build --wait --wait-timeout 180
  healthy
fi
exit 1
