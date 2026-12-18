# S.E.V.I.L'in anlam modelini (intfloat/multilingual-e5-small, MIT) models/ klasorune indirir.
$ErrorActionPreference = 'Stop'
$dir = Join-Path $PSScriptRoot '..\models'
New-Item -ItemType Directory -Force $dir | Out-Null
$base = 'https://huggingface.co/Xenova/multilingual-e5-small/resolve/main'
$files = @{ 'e5-small-int8.onnx' = "$base/onnx/model_quantized.onnx"; 'sentencepiece.bpe.model' = "$base/sentencepiece.bpe.model" }
foreach ($name in $files.Keys) {
    $out = Join-Path $dir $name
    Write-Host "Indiriliyor: $name"
    Invoke-WebRequest -Uri $files[$name] -OutFile $out -UseBasicParsing
}
if ((Get-Item (Join-Path $dir 'e5-small-int8.onnx')).Length -lt 100MB) { throw 'Model dosyasi eksik indi, tekrar deneyin.' }
Write-Host 'Model hazir.'
