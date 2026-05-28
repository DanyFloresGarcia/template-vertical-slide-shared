#Requires -Version 5.1
<#
.SYNOPSIS
    Fase 8: Docker build + smoke test local + ECR push para col-satelites-integracion
.DESCRIPTION
    Ejecutar desde raiz del repo con: .\docs\specs\deploy\deploy-fase8.ps1
    Prereq: Docker Desktop corriendo, AWS_PROFILE=JackAcity configurado
#>

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

# ── Config ──────────────────────────────────────────────────────────────────
$IMAGE_NAME      = "col-satelites-integration"
$IMAGE_TAG       = "1.0"
$IMAGE_FULL      = "${IMAGE_NAME}:${IMAGE_TAG}"
$CONTAINER_NAME  = "col-satelites-smoke"
$HOST_PORT       = 8080
$CONTAINER_PORT  = 8080
$BASE_URL        = "http://localhost:${HOST_PORT}"
$AWS_ACCOUNT     = "426985588491"
$AWS_REGION      = "us-west-2"
$AWS_PROFILE     = "JackAcity"
$ECR_REPO        = "ecr-col-satelite-api-integracion"
$ECR_URI         = "${AWS_ACCOUNT}.dkr.ecr.${AWS_REGION}.amazonaws.com/${ECR_REPO}:latest"
$PROMOTION_ARN   = "arn:aws:secretsmanager:us-west-2:${AWS_ACCOUNT}:secret:secret-col-satelite-api-integracion-GbwHQu"

# ── Helpers ─────────────────────────────────────────────────────────────────
$script:passed = 0
$script:failed = 0

function Pass([string]$msg) {
    Write-Host "  [PASS] $msg" -ForegroundColor Green
    $script:passed++
}

function Fail([string]$msg) {
    Write-Host "  [FAIL] $msg" -ForegroundColor Red
    $script:failed++
}

function Step([string]$title) {
    Write-Host ""
    Write-Host "── $title ──────────────────────────────" -ForegroundColor Cyan
}

function Cleanup {
    $exists = docker ps -a --filter "name=^${CONTAINER_NAME}$" --format "{{.Names}}" 2>$null
    if ($exists -eq $CONTAINER_NAME) {
        Write-Host "  Limpiando container $CONTAINER_NAME..." -ForegroundColor DarkGray
        docker stop $CONTAINER_NAME 2>$null | Out-Null
        docker rm $CONTAINER_NAME 2>$null | Out-Null
    }
}

function Check-Http([string]$url, [string]$label, [int[]]$acceptableCodes = @(200)) {
    try {
        $response = Invoke-WebRequest -Uri $url -UseBasicParsing -TimeoutSec 10 -ErrorAction Stop
        if ($acceptableCodes -contains $response.StatusCode) {
            Pass "${label} → HTTP $($response.StatusCode)"
        } else {
            Fail "${label} → HTTP $($response.StatusCode) (esperado: $($acceptableCodes -join '/'))"
        }
    } catch {
        $code = $_.Exception.Response?.StatusCode.value__
        if ($code -and ($acceptableCodes -contains $code)) {
            Pass "${label} → HTTP ${code}"
        } elseif ($code -eq 404 -and (200, 404 | ForEach-Object { $_ } | Where-Object { $acceptableCodes -contains $_ })) {
            Pass "${label} → HTTP 404 (dato no existe, aceptable)"
        } else {
            Fail "${label} → $($_.Exception.Message)"
        }
    }
}

# ── Inicio ───────────────────────────────────────────────────────────────────
Write-Host ""
Write-Host "╔══════════════════════════════════════════════╗" -ForegroundColor White
Write-Host "║  Fase 8 — Docker Build + Smoke Test + ECR   ║" -ForegroundColor White
Write-Host "╚══════════════════════════════════════════════╝" -ForegroundColor White
Write-Host "  Imagen  : $IMAGE_FULL"
Write-Host "  ECR     : $ECR_URI"
Write-Host "  Profile : $AWS_PROFILE"
Write-Host ""

# Limpiar si existe container previo
Cleanup

# ── PASO 1: Docker Build ─────────────────────────────────────────────────────
Step "PASO 1: Docker Build"

try {
    docker build -t $IMAGE_FULL .
    if ($LASTEXITCODE -eq 0) {
        Pass "Build exitoso: $IMAGE_FULL"
    } else {
        Fail "Build falló (exit $LASTEXITCODE)"
        Write-Host "  ABORT: No se puede continuar sin imagen." -ForegroundColor Red
        exit 1
    }
} catch {
    Fail "Build excepción: $_"
    exit 1
}

# ── PASO 2: Obtener credenciales AWS ─────────────────────────────────────────
Step "PASO 2: Credenciales AWS ($AWS_PROFILE)"

try {
    $credsJson = aws configure export-credentials --profile $AWS_PROFILE 2>&1
    if ($LASTEXITCODE -ne 0) {
        throw "aws configure export-credentials falló: $credsJson"
    }
    $creds = $credsJson | ConvertFrom-Json
    $accessKey    = $creds.AccessKeyId
    $secretKey    = $creds.SecretAccessKey
    $sessionToken = $creds.SessionToken
    Pass "Credenciales obtenidas (AccessKeyId: $($accessKey.Substring(0,8))...)"
} catch {
    Fail "No se pudieron obtener credenciales: $_"
    Write-Host "  TIP: Ejecuta `aws configure list-profiles` para verificar perfil." -ForegroundColor Yellow
    exit 1
}

# ── PASO 3: Run Container ────────────────────────────────────────────────────
Step "PASO 3: Arrancar Container"

$envArgs = @(
    "-e", "ASPNETCORE_ENVIRONMENT=Production",
    "-e", "AWS_REGION=${AWS_REGION}",
    "-e", "AWS_ACCESS_KEY_ID=${accessKey}",
    "-e", "AWS_SECRET_ACCESS_KEY=${secretKey}",
    "-e", "WebSol__Database__PromotionSecretName=${PROMOTION_ARN}",
    "-e", "WebSol__Database__PromotionResultadoSecretName=${PROMOTION_ARN}"
)

if ($sessionToken) {
    $envArgs += "-e", "AWS_SESSION_TOKEN=${sessionToken}"
}

try {
    $containerId = docker run -d --name $CONTAINER_NAME -p "${HOST_PORT}:${CONTAINER_PORT}" @envArgs $IMAGE_FULL
    if ($LASTEXITCODE -ne 0) {
        throw "docker run falló (exit $LASTEXITCODE)"
    }
    Pass "Container arriba: $($containerId.Substring(0,12))"
} catch {
    Fail "No se pudo iniciar container: $_"
    exit 1
}

# Esperar startup
Write-Host "  Esperando startup (8s)..." -ForegroundColor DarkGray
Start-Sleep -Seconds 8

# Verificar que sigue corriendo
$running = docker ps --filter "name=^${CONTAINER_NAME}$" --format "{{.Status}}" 2>$null
if (-not $running) {
    Fail "Container se detuvo. Logs:"
    docker logs $CONTAINER_NAME 2>&1 | Select-Object -Last 20 | ForEach-Object { Write-Host "    $_" -ForegroundColor DarkYellow }
    Cleanup
    exit 1
}
Pass "Container running: $running"

# ── PASO 4: Smoke Tests ──────────────────────────────────────────────────────
Step "PASO 4: Smoke Tests (7 endpoints)"

Check-Http "$BASE_URL/health"                                                                    "/health"                              @(200)
Check-Http "$BASE_URL/health/ready"                                                              "/health/ready"                        @(200)
Check-Http "$BASE_URL/api/websol/ejecutivos-cartera"                                             "/api/websol/ejecutivos-cartera"       @(200)
Check-Http "$BASE_URL/api/reportes/loteria/acumulacion?idDetalle=1"                              "/api/reportes/loteria/acumulacion"    @(200, 404)
Check-Http "$BASE_URL/api/reportes/sorteo/acumulacion?idDetalle=1"                               "/api/reportes/sorteo/acumulacion"     @(200, 404)
Check-Http "$BASE_URL/api/reportes/sorteo/resultado"                                             "/api/reportes/sorteo/resultado"       @(200, 404)
Check-Http "$BASE_URL/api/reportes/loteria/resultado"                                            "/api/reportes/loteria/resultado"      @(200, 404)

# ── PASO 5: Cleanup container ────────────────────────────────────────────────
Step "PASO 5: Cleanup Container"
Cleanup
Pass "Container eliminado"

# ── Verificar smoke tests antes de push ─────────────────────────────────────
if ($script:failed -gt 0) {
    Write-Host ""
    Write-Host "  ABORT ECR PUSH: $($script:failed) smoke test(s) fallaron." -ForegroundColor Red
    Write-Host "  Revisar logs: docker logs $CONTAINER_NAME (ya eliminado, re-correr sin Cleanup)" -ForegroundColor Yellow
    Write-Host ""
    Write-Host "  Resultado: PASS=$($script:passed)  FAIL=$($script:failed)" -ForegroundColor Yellow
    exit 1
}

# ── PASO 6: ECR Push ─────────────────────────────────────────────────────────
Step "PASO 6: ECR Push"

# Login ECR
Write-Host "  Login ECR..." -ForegroundColor DarkGray
try {
    aws ecr get-login-password --region $AWS_REGION --profile $AWS_PROFILE |
        docker login --username AWS --password-stdin "${AWS_ACCOUNT}.dkr.ecr.${AWS_REGION}.amazonaws.com"
    if ($LASTEXITCODE -ne 0) { throw "docker login ECR falló" }
    Pass "ECR login exitoso"
} catch {
    Fail "ECR login: $_"
    exit 1
}

# Tag
docker tag $IMAGE_FULL $ECR_URI
if ($LASTEXITCODE -eq 0) { Pass "Tag: $IMAGE_FULL → $ECR_URI" } else { Fail "Tag falló"; exit 1 }

# Push
Write-Host "  Pushing imagen..." -ForegroundColor DarkGray
docker push $ECR_URI
if ($LASTEXITCODE -eq 0) {
    Pass "Push exitoso: $ECR_URI"
} else {
    Fail "Push falló (exit $LASTEXITCODE)"
    exit 1
}

# Verificar en ECR
Write-Host "  Verificando en ECR..." -ForegroundColor DarkGray
try {
    $images = aws ecr describe-images `
        --repository-name $ECR_REPO `
        --region $AWS_REGION `
        --profile $AWS_PROFILE `
        --query "imageDetails[?contains(imageTags, 'latest')].[imageDigest,imagePushedAt]" `
        --output text 2>&1
    if ($LASTEXITCODE -eq 0 -and $images) {
        Pass "Imagen confirmada en ECR: $($images.ToString().Substring(0, [Math]::Min(60, $images.ToString().Length)))..."
    } else {
        Fail "No se pudo verificar imagen en ECR"
    }
} catch {
    Fail "ECR describe-images: $_"
}

# ── Resumen ──────────────────────────────────────────────────────────────────
Write-Host ""
Write-Host "╔══════════════════════════╗" -ForegroundColor White
Write-Host "║  RESUMEN FASE 8          ║" -ForegroundColor White
Write-Host "╠══════════════════════════╣" -ForegroundColor White
Write-Host "║  PASS : $($script:passed.ToString().PadRight(17))║" -ForegroundColor $(if ($script:failed -eq 0) { "Green" } else { "Yellow" })
Write-Host "║  FAIL : $($script:failed.ToString().PadRight(17))║" -ForegroundColor $(if ($script:failed -eq 0) { "Green" } else { "Red" })
Write-Host "╚══════════════════════════╝" -ForegroundColor White
Write-Host ""

if ($script:failed -eq 0) {
    Write-Host "  FASE 8 COMPLETA — imagen en ECR lista para Fargate." -ForegroundColor Green
} else {
    Write-Host "  FASE 8 INCOMPLETA — revisar errores arriba." -ForegroundColor Red
    exit 1
}
