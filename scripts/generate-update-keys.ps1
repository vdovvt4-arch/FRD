<#
.SYNOPSIS
Generates an RSA-3072 signing keypair for FRD Engine updates.
The private key is saved OUTSIDE the repository in %USERPROFILE%\.frd-secrets\.
NEVER commit or share the private key!
#>
[CmdletBinding()]
param(
    [string]$OutDir = (Join-Path $env:USERPROFILE '.frd-secrets'),
    [string]$KeyId = 'frd-rsa-2026-01'
)
$ErrorActionPreference = 'Stop'

New-Item -ItemType Directory -Path $OutDir -Force | Out-Null
$privPath = Join-Path $OutDir 'frd-update-private.xml'
$pubPath  = Join-Path $OutDir 'frd-update-public.json'

if (Test-Path -LiteralPath $privPath) {
    throw "Private key already exists at $privPath. Move or back it up before regenerating."
}

$rsa = New-Object System.Security.Cryptography.RSACryptoServiceProvider(3072)
$rsa.PersistKeyInCsp = $false
try {
    $privXml = $rsa.ToXmlString($true)
    [System.IO.File]::WriteAllText($privPath, $privXml, (New-Object System.Text.UTF8Encoding($false)))

    $pubParams = $rsa.ExportParameters($false)
    $pubObj = [ordered]@{
        keyId    = $KeyId
        algorithm = 'RSA-SHA256'
        keySize  = 3072
        modulus  = [Convert]::ToBase64String($pubParams.Modulus)
        exponent = [Convert]::ToBase64String($pubParams.Exponent)
    }
    $pubJson = $pubObj | ConvertTo-Json -Depth 4
    [System.IO.File]::WriteAllText($pubPath, $pubJson, (New-Object System.Text.UTF8Encoding($false)))

    Write-Host "[OK] Private key saved (KEEP SECRET, OUTSIDE REPO): $privPath"
    Write-Host "[OK] Public key metadata saved: $pubPath"
    Write-Host "Embed keyId, modulus, and exponent into SDK\frd-desktop-app\FrdUpdater.cs."
}
finally {
    $rsa.Dispose()
}
