#!/usr/bin/env bash
# Starts the local stack the Playwright smoke needs: Postgres, migrations, and the API.
# Placeholder values only; this never touches Google, Gemini or any cloud service.
set -euo pipefail

root="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
cd "$root"

connection="Host=localhost;Port=${E2E_DB_PORT:-55432};Database=interviewcoach;Username=postgres;Password=postgres"
export ConnectionStrings__Postgres="$connection"

mkdir -p artifacts/e2e
if [[ -f artifacts/e2e/api.pid ]]; then
  kill -9 "$(cat artifacts/e2e/api.pid)" 2>/dev/null || true
  rm -f artifacts/e2e/api.pid
fi

# A fresh database, so the smoke always starts from the seeded rows.
docker compose -f docker-compose.test.yml down --volumes
docker compose -f docker-compose.test.yml up -d --wait

dotnet tool restore >/dev/null
dotnet ef database update \
  --project src/InterviewCoach.Infrastructure \
  --startup-project src/InterviewCoach.Api \
  --connection "$connection"

ASPNETCORE_ENVIRONMENT=Testing \
TestAuth__Enabled=true \
ConnectionStrings__Postgres="$connection" \
App__PublicOrigin=http://localhost:3000 \
AllowedGoogleEmail=owner@example.test \
Google__ClientId=test-client \
Google__ClientSecret=test-secret \
DataProtection__KeyEncryptionKey=AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA= \
Gemini__ApiKey=test-gemini-key \
Gemini__EconomyModelId=test-economy \
Gemini__ReasoningModelId=test-reasoning \
Gemini__RateCard__Version=test \
Gemini__RateCard__Models__test-economy__InputPerMillionUsd=1 \
Gemini__RateCard__Models__test-economy__OutputPerMillionUsd=2 \
Gemini__RateCard__Models__test-reasoning__InputPerMillionUsd=3 \
Gemini__RateCard__Models__test-reasoning__OutputPerMillionUsd=4 \
AiBudget__FxPhpPerUsd=58 \
  dotnet run --project src/InterviewCoach.Api --no-launch-profile --urls http://localhost:5080 \
  >artifacts/e2e/api.log 2>&1 &
echo $! >artifacts/e2e/api.pid

for _ in $(seq 1 60); do
  if curl -fsS http://localhost:5080/health/ready >/dev/null 2>&1; then
    echo "API ready on http://localhost:5080; run: npm --prefix web run e2e"
    exit 0
  fi
  sleep 1
done

tail -n 50 artifacts/e2e/api.log
exit 1
