# Downloads the pinned llama.cpp Windows CPU runtime into src\Ayn\runtime\llama.cpp and checks it against the pinned SHA-256.
# Run from the repository root:  powershell -ExecutionPolicy Bypass -File tools\fetch-llama-runtime.ps1
# The build and installer need the runtime folder to exist. It is not stored in git, so run this once on a new machine.

$ErrorActionPreference = 'Stop'

$Tag    = 'b12927'
$Asset  = "llama-$Tag-bin-win-cpu-x64.zip"
$Sha256 = 'b69818710c098cb5bc8ea523916e9ea655d7247c1bd16a37853af6f81d5e018d'
$Url    = "https://github.com/ggml-org/llama.cpp/releases/download/$Tag/$Asset"

$root    = Split-Path -Parent $PSScriptRoot
$target  = Join-Path $root 'src\Ayn\runtime\llama.cpp'
# A fresh, unguessable folder: a fixed name in %TEMP% could be pre-created by another program to swap the files
# between the checksum and the copy.
$work    = Join-Path $env:TEMP ("ayn-llama-" + [guid]::NewGuid().ToString("N"))
$zipPath = Join-Path $work $Asset

New-Item -ItemType Directory $work | Out-Null
try {
Invoke-WebRequest -Uri $Url -OutFile $zipPath

$actual = (Get-FileHash $zipPath -Algorithm SHA256).Hash.ToLowerInvariant()
if ($actual -ne $Sha256) {
    Remove-Item $zipPath -Force
    throw "Checksum mismatch for $Asset. Expected $Sha256 but got $actual. The download was discarded."
}

$extract = Join-Path $work 'extract'
Remove-Item $extract -Recurse -Force -ErrorAction SilentlyContinue
Expand-Archive $zipPath -DestinationPath $extract
New-Item -ItemType Directory -Force $target | Out-Null
Copy-Item (Join-Path $extract '*') $target -Recurse -Force
}
finally {
    Remove-Item $work -Recurse -Force -ErrorAction SilentlyContinue
}

Write-Output "llama.cpp $Tag installed to $target (SHA-256 verified)."
