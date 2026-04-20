$scriptDir = Split-Path -Parent $MyInvocation.MyCommand.Path

$serverPath = Join-Path $scriptDir 'src/server/Animather.Api'
$clientPath = Join-Path $scriptDir 'src/client'

Start-Process -NoNewWindow powershell -ArgumentList "-Command", "Set-Location '$serverPath'; dotnet run"

Start-Sleep -Seconds 3

Start-Process -NoNewWindow powershell -ArgumentList "-Command", "Set-Location '$clientPath'; npm run dev"

Write-Host ""
Write-Host "Animather is starting..." -ForegroundColor Green
Write-Host "  API:    http://localhost:5000" -ForegroundColor Cyan
Write-Host "  Client: http://localhost:5173" -ForegroundColor Cyan
Write-Host ""
Write-Host "Press Ctrl+C to stop both servers." -ForegroundColor Yellow

try { while ($true) { Start-Sleep -Seconds 1 } }
finally {
    Stop-Process -Name "dotnet" -ErrorAction SilentlyContinue
    Stop-Process -Name "node" -ErrorAction SilentlyContinue
}
