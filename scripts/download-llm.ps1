# S.E.V.I.L'in bilgi modelini (Qwen3-4B-Instruct-2507, Apache 2.0, Unsloth'un Q4_K_M derlemesi ~2,5 GB) models/ klasorune indirir.
# Komut olmayan isteklerde (genel soru, haber ozeti, anlasilmayan cumle) kullanilir; tamamen yerel calisir.
$ErrorActionPreference = 'Stop'
$dir = Join-Path $PSScriptRoot '..\models'
New-Item -ItemType Directory -Force $dir | Out-Null
$out = Join-Path $dir 'qwen3-4b-instruct-2507-q4_k_m.gguf'
$url = 'https://huggingface.co/unsloth/Qwen3-4B-Instruct-2507-GGUF/resolve/main/Qwen3-4B-Instruct-2507-Q4_K_M.gguf'
Write-Host 'Indiriliyor: Qwen3-4B-Instruct-2507-Q4_K_M.gguf (~2,5 GB)'
curl.exe -L --fail --retry 3 -C - -o $out $url
if ((Get-Item $out).Length -lt 2GB) { throw 'Model dosyasi eksik indi, tekrar calistirin (kaldigi yerden devam eder).' }
Write-Host 'Bilgi modeli hazir.'
