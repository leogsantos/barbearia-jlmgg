# Sobe tudo, espera a API ficar pronta e abre o app, o site, o Swagger e o Mailpit.
# Uso (PowerShell, na pasta deploy): .\abrir.ps1
Set-Location $PSScriptRoot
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
