# Publishes a version: builds it, signs it with the key that stays on this PC and pushes it to GitHub.
# Usage: publish.cmd 1.0.1          (first time: publish.cmd 1.0.0 owner/repository)
param([Parameter(Mandatory)][ValidatePattern('^\d{1,5}\.\d{1,5}\.\d{1,5}$')][string]$Version, [string]$Repository,
  [string]$KeyFolder = "$env:USERPROFILE\.p2p-screen-share", [switch]$NoPush)
$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot
Add-Type -AssemblyName System.Security
$utf8 = New-Object Text.UTF8Encoding $true
$source = "$PSScriptRoot\src\Update.cs"
$original = $code = [IO.File]::ReadAllText($source)
function Get-Field($name) { [regex]::Match($code, "const string $name = `"([^`"]*)`"").Groups[1].Value }
function Set-Field($name, $value) { [regex]::Replace($script:code, "(const string $name = )`"[^`"]*`"", { param($m) $m.Groups[1].Value + '"' + $value + '"' }) }

if ($Repository) { if ($Repository -notmatch '^[\w-]+/[\w.-]+$') { throw 'Use the format owner/repository' }; $code = Set-Field 'Repository' $Repository }
if (-not (Get-Field 'Repository')) { throw 'The first time, also give the repository: publish.cmd 1.0.0 owner/repository' }
if ([version]$Version -le [version](Get-Field 'AppVersion')) { throw "The version must be higher than $(Get-Field 'AppVersion')" }

# The private key is encrypted by Windows for your user. It never goes into the repository.
$keyFile = "$KeyFolder\signing-key.dat"
$rsa = New-Object Security.Cryptography.RSACng 3072
if (Test-Path $keyFile) {
  $rsa.FromXmlString([Text.Encoding]::UTF8.GetString([Security.Cryptography.ProtectedData]::Unprotect([IO.File]::ReadAllBytes($keyFile), $null, 'CurrentUser')))
} elseif (Get-Field 'PublicKey') {
  throw "Signing key not found at $keyFile. Without it, existing installs will not accept this version."
} else {
  New-Item -ItemType Directory -Force $KeyFolder | Out-Null
  [IO.File]::WriteAllBytes($keyFile, [Security.Cryptography.ProtectedData]::Protect([Text.Encoding]::UTF8.GetBytes($rsa.ToXmlString($true)), $null, 'CurrentUser'))
  Write-Host "Signing key created at $keyFile"
}
$public = $rsa.ToXmlString($false)
if ((Get-Field 'PublicKey') -and (Get-Field 'PublicKey') -ne $public) { throw 'The key on this PC is not the one used by the published program.' }
$code = Set-Field 'PublicKey' $public
$code = Set-Field 'AppVersion' $Version

try {
  [IO.File]::WriteAllText($source, $code, $utf8)
  & "$PSScriptRoot\build.cmd"; if ($LASTEXITCODE) { throw 'The build failed.' }
  New-Item -ItemType Directory -Force dist | Out-Null
  Copy-Item P2PScreenShare.exe dist\P2PScreenShare.exe -Force   # name the update button downloads
  Get-ChildItem dist | Where-Object Name -match '^(Telinha|P2PScreenShare)-[\d.]+\.exe$' | Remove-Item
  Copy-Item P2PScreenShare.exe "dist\Telinha-$Version.exe"   # name people download
  $hash = (Get-FileHash dist\P2PScreenShare.exe -Algorithm SHA256).Hash.ToLower()
  $signature = $rsa.SignData([Text.Encoding]::ASCII.GetBytes("P2PScreenShare|$Version|$hash"), [Security.Cryptography.HashAlgorithmName]::SHA256, [Security.Cryptography.RSASignaturePadding]::Pss)
  $manifest = "$Version`n$hash`n$([Convert]::ToBase64String($signature))`n"
  [IO.File]::WriteAllText("$PSScriptRoot\dist\update.txt", $manifest)
  [IO.File]::WriteAllText("$PSScriptRoot\dist\atualizacao.txt", $manifest)   # name read by version 1.0.0
} catch { [IO.File]::WriteAllText($source, $original, $utf8); throw }
foreach ($file in 'README.md', 'README.en.md') {
  if (-not (Test-Path $file)) { continue }
  $text = [IO.File]::ReadAllText("$PSScriptRoot\$file")
  [IO.File]::WriteAllText("$PSScriptRoot\$file", [regex]::Replace($text, 'Telinha(-\d+\.\d+\.\d+)?\.exe(?=\)\]\(|\?raw)', "Telinha-$Version.exe"))
}
Write-Host "Version $Version built and signed."
if ($NoPush) { return }

if (-not (git remote)) { git remote add origin "https://github.com/$(Get-Field 'Repository').git" }
git add -A; if ($LASTEXITCODE) { throw 'git add failed' }
git commit -m "Release v$Version"; if ($LASTEXITCODE) { throw 'git commit failed' }
git push -u origin main; if ($LASTEXITCODE) { throw 'The push failed. Fix it and run: git push -u origin main' }
Write-Host "Published. Running copies will see the update within about 30 minutes."
