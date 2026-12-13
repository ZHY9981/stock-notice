# Creates a local code-signing certificate for local Authenticode testing.
# Trusts its public key for the current user (Root + TrustedPublisher).
# Note: a self-signed certificate has no SmartScreen reputation, so it does not
# by itself stop "Windows protected your PC"; the normal build is unsigned.

$ErrorActionPreference = 'Stop'

$subject = 'CN=ZHY Stock Notice (local)'
$existing = Get-ChildItem Cert:\CurrentUser\My |
    Where-Object { $_.Subject -eq $subject -and $_.HasPrivateKey } |
    Select-Object -First 1

if ($existing) {
    Write-Host ('Using existing certificate ' + $existing.Thumbprint)
    $cert = $existing
}
else {
    $cert = New-SelfSignedCertificate `
        -Type CodeSigningCert `
        -Subject $subject `
        -KeyUsage DigitalSignature `
        -KeyExportPolicy Exportable `
        -CertStoreLocation Cert:\CurrentUser\My `
        -NotAfter (Get-Date).AddYears(10)
    Write-Host ('Created certificate ' + $cert.Thumbprint)
}

$cerPath = Join-Path $env:TEMP 'stocknotice-signing.cer'
Export-Certificate -Cert $cert -FilePath $cerPath -Force | Out-Null

# Root makes the chain valid. TrustedPublisher is what lets SmartScreen treat
# the certificate as a recognized code-signing publisher.
certutil -user -addstore -f Root $cerPath | Out-Null
if ($LASTEXITCODE -ne 0) { throw 'Could not add the certificate to the Root store.' }

certutil -user -addstore -f TrustedPublisher $cerPath | Out-Null
if ($LASTEXITCODE -ne 0) { throw 'Could not add the certificate to the TrustedPublisher store.' }

Write-Host 'Public key trusted for the current user (Root + TrustedPublisher).'
Write-Host 'Done. Run build.ps1 to produce a signed executable.'
