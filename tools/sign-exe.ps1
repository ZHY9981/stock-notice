# Signs the built executable with the local code-signing certificate for local
# Authenticode testing. A self-signed certificate does not build SmartScreen
# reputation, so this does not reliably remove "Windows protected your PC".
# The normal build is unsigned; use a trusted CA/EV certificate for distribution.

param(
    [Parameter(Mandatory = $true)]
    [string]$Path
)

$ErrorActionPreference = 'Stop'

if (-not (Test-Path -LiteralPath $Path)) {
    throw "File not found: $Path"
}

$cert = Get-ChildItem Cert:\CurrentUser\My |
    Where-Object { $_.Subject -like '*CN=ZHY Stock Notice (local)*' -and $_.HasPrivateKey } |
    Select-Object -First 1

if (-not $cert) {
    Write-Warning 'Local signing certificate not found; the build stays unsigned.'
    Write-Warning 'Recreate it with tools\make-signing-cert.ps1 (see AGENTS.md).'
    exit 0
}

$signature = Set-AuthenticodeSignature -FilePath $Path -Certificate $cert -HashAlgorithm SHA256
if ($signature.Status -ne 'Valid') {
    Write-Warning ('Signing failed: ' + $signature.Status + '. The build stays unsigned.')
    exit 0
}

Write-Host ('Signed with ' + $cert.Subject + ' (' + $cert.Thumbprint + ')')
