# Starts the local stack the Playwright smoke needs: Postgres, migrations, and the API.
# Placeholder values only; this never touches Google, Gemini or any cloud service.
$ErrorActionPreference = "Stop"

$root = Split-Path -Parent $PSScriptRoot
Set-Location $root

$dbPort = if ($env:E2E_DB_PORT) { $env:E2E_DB_PORT } else { "55432" }
$connection = "Host=localhost;Port=$dbPort;Database=interviewcoach;Username=postgres;Password=postgres"
$env:ConnectionStrings__Postgres = $connection

# Stop a previous run of the smoke API, so the script can be run again.
$listener = Get-NetTCPConnection -LocalPort 5080 -State Listen -ErrorAction SilentlyContinue
if ($listener) { $listener | ForEach-Object { Stop-Process -Id $_.OwningProcess -Force -ErrorAction SilentlyContinue } }

# A fresh database, so the smoke always starts from the seeded rows.
docker compose -f docker-compose.test.yml down --volumes
docker compose -f docker-compose.test.yml up -d --wait
if ($LASTEXITCODE -ne 0) { throw "docker compose up failed" }

dotnet tool restore | Out-Null
dotnet restore src/InterviewCoach.Api | Out-Null
if ($LASTEXITCODE -ne 0) { throw "restore failed" }
dotnet ef database update `
  --project src/InterviewCoach.Infrastructure `
  --startup-project src/InterviewCoach.Api `
  --connection $connection
if ($LASTEXITCODE -ne 0) { throw "database update failed" }

dotnet run --project src/InterviewCoach.Api -c Release -- publish-career-profiles --content (Join-Path $root "content/career-profiles")
if ($LASTEXITCODE -ne 0) { throw "career profile publish failed" }

New-Item -ItemType Directory -Force artifacts/e2e | Out-Null

$env:ASPNETCORE_ENVIRONMENT = "Testing"
$env:TestAuth__Enabled = "true"
$env:TestStorage__Enabled = "true"
$env:TestReset__Enabled = "true"
$env:TestAi__Enabled = "true"
$env:R2__AccountId = "test-account"
$env:R2__AccessKeyId = "test-key"
$env:R2__SecretAccessKey = "test-secret"
$env:R2__Bucket = "test-bucket"
$env:App__PublicOrigin = "http://localhost:3000"
$env:AllowedGoogleEmail = "owner@example.test"
$env:Google__ClientId = "test-client"
$env:Google__ClientSecret = "test-secret"
$env:DataProtection__KeyEncryptionKey = "AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA="
$env:UserKeyEncryption__Keys__1 = "AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA="
$env:Gemini__ApiKey = "test-gemini-key"
$env:Gemini__EconomyModelId = "test-economy"
$env:Gemini__ReasoningModelId = "test-reasoning"
$env:Gemini__RateCard__Version = "test"
${env:Gemini__RateCard__Models__test-economy__InputPerMillionUsd} = "1"
${env:Gemini__RateCard__Models__test-economy__OutputPerMillionUsd} = "2"
${env:Gemini__RateCard__Models__test-reasoning__InputPerMillionUsd} = "3"
${env:Gemini__RateCard__Models__test-reasoning__OutputPerMillionUsd} = "4"
$env:AiBudget__FxPhpPerUsd = "58"
$env:Features__InterviewReadiness = "true"
$env:Features__DraftDesignProblems = "true"
$env:Features__GuidedProject = "true"
$env:Features__DraftProjects = "true"
$env:Features__CodingCertificates = "true"
$env:Features__KnowledgeChecks = "true"
$env:Features__DraftKnowledgeChecks = "true"
# The specs share one account and one IP address, and run fast enough to reach the default limits.
$env:RateLimiting__Auth__PermitLimit = "100000"
$env:RateLimiting__Fallback__PermitLimit = "100000"

# Through cmd so the API owns its log file and this script can exit while it runs.
$api = Start-Process cmd `
  -ArgumentList "/c", "dotnet run --project src/InterviewCoach.Api --no-launch-profile --urls http://localhost:5080 > artifacts\e2e\api.log 2>&1" `
  -WindowStyle Hidden `
  -PassThru
$api.Id | Set-Content artifacts/e2e/api.pid

$ready = $false
for ($attempt = 0; $attempt -lt 60 -and -not $ready; $attempt++) {
  curl.exe -fsS -o NUL http://localhost:5080/health/ready 2>$null
  if ($LASTEXITCODE -eq 0) {
    $ready = $true
  } else {
    Start-Sleep -Seconds 1
  }
}

if ($ready) {
  $profileCount = docker compose -f docker-compose.test.yml exec -T postgres psql -U postgres -d interviewcoach -tAc "SELECT count(*) FROM career_profiles WHERE lifecycle_status = 'active' AND current_version_number IS NOT NULL"
  if ($LASTEXITCODE -ne 0) {
    Write-Error "Could not query published Career Profiles"
    exit 1
  }
  if ("$profileCount".Trim() -ne "11") {
    Write-Error "Expected 11 active published Career Profiles, found: $profileCount"
    exit 1
  }
  Write-Host "API ready on http://localhost:5080; run: npm --prefix web run e2e"
  exit 0
}

Get-Content artifacts/e2e/api.log -Tail 50
exit 1
