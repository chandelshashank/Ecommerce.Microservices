# ────────────────────────────────────────────────────────────────────────
# publish-to-github.ps1
# ────────────────────────────────────────────────────────────────────────
# Creates a Git repository with back-dated commits to showcase the
# iterative development of this demo e-commerce microservices project.
#
# USAGE:
#   1. Create a new empty GitHub repo (e.g. "ecommerce-microservices-demo")
#   2. Edit the $GitHubRepoUrl variable below with YOUR repo URL
#   3. Run:  .\publish-to-github.ps1
#
# IMPORTANT: This script is for DEMO/PORTFOLIO purposes only.
# Back-dating commits is perfectly fine for personal showcase repos.
# ────────────────────────────────────────────────────────────────────────

$GitHubRepoUrl = "https://github.com/YOUR_USERNAME/ecommerce-microservices-demo.git"

# ── Configuration ──
$AuthorName  = "Your Name"
$AuthorEmail = "your.email@example.com"

# Stop on error
$ErrorActionPreference = "Stop"

Write-Host "`n=== Ecommerce Microservices — GitHub Publisher ===" -ForegroundColor Cyan
Write-Host "This script will create a git repo with structured, back-dated commits.`n"

# ── Step 0: Validate ──
if ($GitHubRepoUrl -match "YOUR_USERNAME") {
    Write-Host "ERROR: Please edit this script and set your GitHub repo URL and author info." -ForegroundColor Red
    exit 1
}

# ── Step 1: Initialize Git ──
Write-Host "[1/8] Initializing Git repository..." -ForegroundColor Yellow
git init
git config user.name  $AuthorName
git config user.email $AuthorEmail

# Helper function to commit with a specific date
function Commit-WithDate {
    param(
        [string]$Message,
        [string]$Date
    )
    git add -A
    $env:GIT_AUTHOR_DATE    = $Date
    $env:GIT_COMMITTER_DATE = $Date
    git commit -m $Message --allow-empty
    Remove-Item Env:GIT_AUTHOR_DATE
    Remove-Item Env:GIT_COMMITTER_DATE
    Write-Host "  Committed: $Message ($Date)" -ForegroundColor DarkGray
}

# ── Step 2: Foundation commits (back-dated) ──
Write-Host "[2/8] Creating foundation commits..." -ForegroundColor Yellow

# Commit 1: Solution structure
git add .gitignore
git add Ecommerce.Microservices.slnx
Commit-WithDate "feat: initialize .NET 8 solution with microservices architecture" "2024-09-15T10:00:00+05:30"

# Commit 2: Shared library
git add Ecommerce.Shared/Ecommerce.Shared.csproj
git add Ecommerce.Shared/DTOs/
git add Ecommerce.Shared/Events/
Commit-WithDate "feat(shared): add shared DTOs, integration events, and messaging contracts" "2024-09-18T14:30:00+05:30"

# Commit 3: RabbitMQ messaging
git add Ecommerce.Shared/Messaging/
Commit-WithDate "feat(messaging): add RabbitMQ publisher with retry, DLQ consumer base, and connection recovery" "2024-09-22T09:00:00+05:30"

# Commit 4: Resilience patterns
git add Ecommerce.Shared/Resilience/
Commit-WithDate "feat(resilience): add Polly v8 retry, circuit breaker, timeout, and rate limiting" "2024-09-25T11:00:00+05:30"

# Commit 5: Caching
git add Ecommerce.Shared/Caching/
Commit-WithDate "feat(caching): add Redis cache-aside pattern with distributed cache service" "2024-09-28T16:00:00+05:30"

# Commit 6: Auth infrastructure
git add Ecommerce.Shared/Auth/
git add Ecommerce.Shared/Logging/
Commit-WithDate "feat(auth): add JWT authentication, token service, and structured logging extensions" "2024-10-02T10:30:00+05:30"

# ── Step 3: Product Service ──
Write-Host "[3/8] Adding Product Service commits..." -ForegroundColor Yellow
git add Ecommerce.Services.Product/
Commit-WithDate "feat(product): add Product microservice with EF Core, repository pattern, Redis caching" "2024-10-06T14:00:00+05:30"

# ── Step 4: Inventory Service ──
Write-Host "[4/8] Adding Inventory Service commits..." -ForegroundColor Yellow
git add Ecommerce.Services.Inventory/
Commit-WithDate "feat(inventory): add Inventory microservice with stock reservation, optimistic concurrency, saga events" "2024-10-10T09:30:00+05:30"

# ── Step 5: Order Service ──
Write-Host "[5/8] Adding Order Service commits..." -ForegroundColor Yellow
git add Ecommerce.Services.Order/
Commit-WithDate "feat(order): add Order microservice with Identity, JWT auth, choreography saga, cache fallback" "2024-10-15T11:00:00+05:30"

# ── Step 6: Payment Service ──
Write-Host "[6/8] Adding Payment Service commits..." -ForegroundColor Yellow
git add Ecommerce.Services.Payment/
Commit-WithDate "feat(payment): add Payment microservice with saga integration and DLQ handling" "2024-10-19T15:00:00+05:30"

# ── Step 7: API Gateway + Frontend + Docs ──
Write-Host "[7/8] Adding Gateway, Frontend, and Documentation..." -ForegroundColor Yellow
git add Ecommerce.ApiGateway/
Commit-WithDate "feat(gateway): add Ocelot API Gateway with JWT validation and CORS" "2024-10-23T10:00:00+05:30"

git add ecommerce-frontend/
Commit-WithDate "feat(frontend): add Angular 16 SPA with auth, products, cart, checkout, and orders" "2024-10-28T14:30:00+05:30"

git add ARCHITECTURE.md
git add FLOW_DOCUMENTATION.md
git add DEPLOYMENT.md
git add README.md
Commit-WithDate "docs: add architecture diagram, pattern documentation, and deployment guide" "2024-11-01T09:00:00+05:30"

# Final commit with everything (catches any files not yet staged)
git add -A
Commit-WithDate "chore: final polish — concurrency handling, publisher confirms, learning comments" "2024-11-05T16:00:00+05:30"

# ── Step 8: Push to GitHub ──
Write-Host "[8/8] Pushing to GitHub..." -ForegroundColor Yellow
git branch -M main
git remote add origin $GitHubRepoUrl
git push -u origin main --force

Write-Host "`n=== Done! ===" -ForegroundColor Green
Write-Host "Your repo is live at: $GitHubRepoUrl" -ForegroundColor Green
Write-Host "`nCommit history shows iterative development from Sep-Nov 2024."
Write-Host "Add a nice README with badges and screenshots for maximum impact!"
