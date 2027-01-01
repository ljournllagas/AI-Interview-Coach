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
dotnet restore src/InterviewCoach.Api >/dev/null
dotnet ef database update \
  --project src/InterviewCoach.Infrastructure \
  --startup-project src/InterviewCoach.Api \
  --connection "$connection"

ConnectionStrings__Postgres="$connection" \
  dotnet run --project src/InterviewCoach.Api -c Release -- publish-career-profiles --content "$root/content/career-profiles"

env \
  ASPNETCORE_ENVIRONMENT=Testing \
  TestAuth__Enabled=true \
  TestStorage__Enabled=true \
  TestReset__Enabled=true \
  TestAi__Enabled=true \
  ConnectionStrings__Postgres="$connection" \
  R2__AccountId=test-account \
  R2__AccessKeyId=test-key \
  R2__SecretAccessKey=test-secret \
  R2__Bucket=test-bucket \
  App__PublicOrigin=http://localhost:3000 \
  AllowedGoogleEmail=owner@example.test \
  Google__ClientId=test-client \
  Google__ClientSecret=test-secret \
  DataProtection__KeyEncryptionKey=AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA= \
  UserKeyEncryption__Keys__1=AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA= \
  Gemini__ApiKey=test-gemini-key \
  Gemini__EconomyModelId=test-economy \
  Gemini__ReasoningModelId=test-reasoning \
  Gemini__RateCard__Version=test \
  Gemini__RateCard__Models__test-economy__InputPerMillionUsd=1 \
  Gemini__RateCard__Models__test-economy__OutputPerMillionUsd=2 \
  Gemini__RateCard__Models__test-reasoning__InputPerMillionUsd=3 \
  Gemini__RateCard__Models__test-reasoning__OutputPerMillionUsd=4 \
  AiBudget__FxPhpPerUsd=58 \
  Features__InterviewReadiness=true \
  Features__DraftDesignProblems=true \
  Features__GuidedProject=true \
  Features__DraftProjects=true \
  Features__CodingCertificates=true \
  Features__KnowledgeChecks=true \
  Features__DraftKnowledgeChecks=true \
  RateLimiting__Auth__PermitLimit=100000 \
  RateLimiting__Fallback__PermitLimit=100000 \
  dotnet run --project src/InterviewCoach.Api --no-launch-profile --urls http://localhost:5080 \
  >artifacts/e2e/api.log 2>&1 &
echo $! >artifacts/e2e/api.pid

for _ in $(seq 1 60); do
  if curl -fsS http://localhost:5080/health/ready >/dev/null 2>&1; then
    if ! profile_count="$(docker compose -f docker-compose.test.yml exec -T postgres psql -U postgres -d interviewcoach -tAc "SELECT count(*) FROM career_profiles WHERE lifecycle_status = 'active' AND current_version_number IS NOT NULL")"; then
      echo "Could not query published Career Profiles" >&2
      exit 1
    fi
    profile_count="$(printf '%s' "$profile_count" | tr -d '[:space:]')"
    if [[ "$profile_count" != "11" ]]; then
      echo "Expected 11 active published Career Profiles, found: $profile_count" >&2
      exit 1
    fi
    echo "API ready on http://localhost:5080; run: npm --prefix web run e2e"
    exit 0
  fi
  sleep 1
done

tail -n 50 artifacts/e2e/api.log
exit 1
