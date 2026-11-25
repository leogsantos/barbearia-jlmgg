# Sobe tudo, espera a API ficar pronta e abre o app, o site, o Swagger e o Mailpit.
# Uso (PowerShell, na pasta deploy): .\abrir.ps1
Set-Location $PSScriptRoot
$envFile = Join-Path $PSScriptRoot ".env"
if (-not (Test-Path $envFile)) {
    Copy-Item (Join-Path $PSScriptRoot ".env.example") $envFile
}

# O Compose exige esta senha para provisionar o login restrito do banco.
# O .env é local e ignorado pelo Git; gere um valor aleatório se estiver vazio.
$envLines = @(Get-Content $envFile)
$passwordLine = $envLines | Where-Object { $_ -match '^\s*BARBER_APP_PASSWORD\s*=' } | Select-Object -First 1
if (-not $passwordLine -or $passwordLine -match '^\s*BARBER_APP_PASSWORD\s*=\s*(#.*)?$') {
    $bytes = New-Object byte[] 32
    $rng = [Security.Cryptography.RandomNumberGenerator]::Create()
    try { $rng.GetBytes($bytes) } finally { $rng.Dispose() }
    $password = "Aa1!$([BitConverter]::ToString($bytes).Replace('-', ''))"

    if ($passwordLine) {
        $envLines = @($envLines | ForEach-Object {
            if ($_ -match '^\s*BARBER_APP_PASSWORD\s*=') { "BARBER_APP_PASSWORD=$password" } else { $_ }
        })
    } else {
        $envLines += "BARBER_APP_PASSWORD=$password"
    }
    Set-Content -Path $envFile -Value $envLines -Encoding ASCII
    Write-Host "Senha local BARBER_APP_PASSWORD criada em deploy/.env."
}

# Imagem velha roda migrations velhas; sem login/rede, segue com as locais.
docker compose pull
if ($LASTEXITCODE -ne 0) { Write-Warning "Nao deu para baixar as imagens novas (docker login ghcr.io?). Usando as locais." }

docker compose up -d
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

Write-Host "Esperando a API subir (a primeira vez cria o banco)..."
# 127.0.0.1 de proposito: "localhost" tenta IPv6 primeiro e estoura o tempo no PowerShell 5.1
for ($i = 0; $i -lt 60; $i++) {
    try { if ((Invoke-WebRequest http://127.0.0.1:5174/health -UseBasicParsing -TimeoutSec 2).StatusCode -eq 200) { break } } catch {}
    Start-Sleep -Seconds 3
}
if ($i -eq 60) { Write-Error "A API nao respondeu. Veja: docker compose logs api"; exit 1 }

"http://localhost:8080", "http://localhost:5173", "http://localhost:5174/swagger", "http://localhost:8025" |
    ForEach-Object { Start-Process $_ }
