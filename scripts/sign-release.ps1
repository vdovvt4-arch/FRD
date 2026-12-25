<#
.SYNOPSIS
Signs an FRD Engine release manifest using your local RSA-3072 private key
and optionally uploads the release binary and manifest.json to Cloudflare Workers.
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$Version,
    [Parameter(Mandatory)][string]$ServerUrl,
    [string]$MinVersion = '1.0.0',
    [string]$Notes = '',
    [string]$KeyId = 'frd-rsa-2026-01',
    [string]$PrivateKeyPath = '',
    [string]$FrdExePath = '',
    [string]$OutputDir = '',
    [switch]$IncludeCore,
    [switch]$Upload
)
$ErrorActionPreference = 'Stop'

$repoRoot = Split-Path -Parent $PSScriptRoot
if (-not $PrivateKeyPath) { $PrivateKeyPath = Join-Path $env:USERPROFILE '.frd-secrets\frd-update-private.xml' }
if (-not $FrdExePath) { $FrdExePath = Join-Path $repoRoot 'FRD.exe' }
if (-not $OutputDir) { $OutputDir = Join-Path $repoRoot 'dist' }

if ($Version -notmatch '^\d+\.\d+\.\d+(-[A-Za-z0-9.-]+)?$') {
    throw "Invalid semantic version: $Version"
}
$baseUrl = $ServerUrl.TrimEnd('/')
if (-not $baseUrl.StartsWith('https://', [StringComparison]::OrdinalIgnoreCase)) {
    throw 'ServerUrl must start with https://'
}
if (-not (Test-Path -LiteralPath $PrivateKeyPath -PathType Leaf)) {
    throw "Private key not found at $PrivateKeyPath. Run scripts\generate-update-keys.ps1 first."
}
if (-not (Test-Path -LiteralPath $FrdExePath -PathType Leaf)) {
    throw "FRD.exe not found at $FrdExePath. Run scripts\build-frd.ps1 first."
}

New-Item -ItemType Directory -Path $OutputDir -Force | Out-Null

function Get-FileEntry([string]$Path, [string]$Target, [string]$ReleaseName) {
    $fi = Get-Item -LiteralPath $Path
    $sha = (Get-FileHash -LiteralPath $Path -Algorithm SHA256).Hash.ToUpperInvariant()
    $url = "$baseUrl/v1/download/$ReleaseName"
    return [ordered]@{
        name   = $ReleaseName
        target = $Target
        sha256 = $sha
        size   = [int64]$fi.Length
        url    = $url
        _local = $Path
    }
}

$rawFiles = @()
$rawFiles += Get-FileEntry -Path $FrdExePath -Target 'FRD.exe' -ReleaseName "FRD-$Version.exe"
if ($IncludeCore) {
    $corePath = Join-Path (Split-Path -Parent $PSScriptRoot) 'Engine\FRD-Core.exe'
    if (-not (Test-Path -LiteralPath $corePath -PathType Leaf)) {
        throw "FRD-Core.exe not found at $corePath"
    }
    $rawFiles += Get-FileEntry -Path $corePath -Target 'Engine/FRD-Core.exe' -ReleaseName "FRD-Core-$Version.exe"
}

$publishedAt = [DateTime]::UtcNow.ToString('yyyy-MM-ddTHH:mm:ssZ')

# Canonical payload MUST match FrdUpdater.BuildCanonicalPayload() byte-for-byte
$sb = New-Object System.Text.StringBuilder
[void]$sb.Append("FRD-UPDATE-V1`n")
[void]$sb.Append("$Version`n")
[void]$sb.Append("$publishedAt`n")
[void]$sb.Append("$MinVersion`n")
foreach ($f in $rawFiles) {
    [void]$sb.Append("$($f.name)|$($f.target)|$($f.sha256)|$($f.size)|$($f.url)`n")
}
$payloadBytes = [System.Text.Encoding]::UTF8.GetBytes($sb.ToString())

$rsa = New-Object System.Security.Cryptography.RSACryptoServiceProvider
$rsa.PersistKeyInCsp = $false
try {
    $rsa.FromXmlString([System.IO.File]::ReadAllText($PrivateKeyPath, [System.Text.Encoding]::UTF8))
    $sigBytes = $rsa.SignData($payloadBytes, [System.Security.Cryptography.CryptoConfig]::MapNameToOID('SHA256'))
    $signature = [Convert]::ToBase64String($sigBytes)
}
finally {
    $rsa.Dispose()
}

$manifestFiles = @()
foreach ($f in $rawFiles) {
    $manifestFiles += [ordered]@{
        name   = $f.name
        target = $f.target
        sha256 = $f.sha256
        size   = $f.size
        url    = $f.url
    }
}

$manifest = [ordered]@{
    schemaVersion = 1
    version       = $Version
    minVersion    = $MinVersion
    publishedAt   = $publishedAt
    notes         = $Notes
    keyId         = $KeyId
    signature     = $signature
    files         = $manifestFiles
}

$manifestPath = Join-Path $OutputDir 'manifest.json'
$manifestJson = $manifest | ConvertTo-Json -Depth 6
[System.IO.File]::WriteAllText($manifestPath, $manifestJson, (New-Object System.Text.UTF8Encoding($false)))
Write-Host "[OK] Signed manifest written to: $manifestPath"

if ($Upload) {
    $token = $env:FRD_ADMIN_TOKEN
    if (-not $token) {
        throw 'Set $env:FRD_ADMIN_TOKEN before using -Upload.'
    }
    $authHeaders = @{ Authorization = "Bearer $token" }
    foreach ($f in $rawFiles) {
        Write-Host "[UP] Uploading $($f.name) ($($f.size) bytes)..."
        $upHeaders = @{
            Authorization  = "Bearer $token"
            'X-FRD-SHA256' = $f.sha256
        }
        $resp = Invoke-RestMethod -Method Put -Uri "$baseUrl/v1/admin/releases/$($f.name)" -Headers $upHeaders -InFile $f._local -ContentType 'application/octet-stream'
        Write-Host "[OK] Uploaded $($resp.filename) (etag=$($resp.etag))"
    }
    Write-Host "[UP] Publishing signed manifest..."
    $mResp = Invoke-RestMethod -Method Put -Uri "$baseUrl/v1/admin/manifest" -Headers $authHeaders -Body ([System.Text.Encoding]::UTF8.GetBytes($manifestJson)) -ContentType 'application/json; charset=utf-8'
    Write-Host "[OK] Published version $($mResp.version) (keyId=$($mResp.keyId))"
}
