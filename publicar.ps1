# Publica uma versão: compila, assina com a chave que fica só neste PC e envia ao GitHub.
# Uso: publicar.cmd 1.0.1          (na primeira vez: publicar.cmd 1.0.0 dono/repositorio)
param([Parameter(Mandatory)][ValidatePattern('^\d{1,5}\.\d{1,5}\.\d{1,5}$')][string]$Versao, [string]$Repositorio,
  [string]$PastaChave = "$env:USERPROFILE\.p2p-screen-share", [switch]$SemEnviar)
$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot
Add-Type -AssemblyName System.Security
$utf8 = New-Object Text.UTF8Encoding $true
$fonte = "$PSScriptRoot\P2PScreenShare.cs"
$original = $cs = [IO.File]::ReadAllText($fonte)
function Get-Campo($nome) { [regex]::Match($cs, "const string $nome = `"([^`"]*)`"").Groups[1].Value }
function Set-Campo($nome, $valor) { [regex]::Replace($script:cs, "(const string $nome = )`"[^`"]*`"", { param($m) $m.Groups[1].Value + '"' + $valor + '"' }) }

if ($Repositorio) { if ($Repositorio -notmatch '^[\w-]+/[\w.-]+$') { throw 'Use o formato dono/repositorio' }; $cs = Set-Campo 'Repositorio' $Repositorio }
if (-not (Get-Campo 'Repositorio')) { throw 'Na primeira vez, informe tambem o repositorio: publicar.cmd 1.0.0 dono/repositorio' }
if ([version]$Versao -le [version](Get-Campo 'Versao')) { throw "A versao precisa ser maior que $(Get-Campo 'Versao')" }

# A chave privada fica cifrada pelo Windows para o seu usuario. Nunca vai para o repositorio.
$arquivoChave = "$PastaChave\chave-de-assinatura.dat"
$rsa = New-Object Security.Cryptography.RSACng 3072
if (Test-Path $arquivoChave) {
  $rsa.FromXmlString([Text.Encoding]::UTF8.GetString([Security.Cryptography.ProtectedData]::Unprotect([IO.File]::ReadAllBytes($arquivoChave), $null, 'CurrentUser')))
} elseif (Get-Campo 'ChavePublica') {
  throw "Nao achei a chave de assinatura em $arquivoChave. Sem ela, quem ja tem o programa nao aceita esta versao."
} else {
  New-Item -ItemType Directory -Force $PastaChave | Out-Null
  [IO.File]::WriteAllBytes($arquivoChave, [Security.Cryptography.ProtectedData]::Protect([Text.Encoding]::UTF8.GetBytes($rsa.ToXmlString($true)), $null, 'CurrentUser'))
  Write-Host "Chave de assinatura criada em $arquivoChave"
}
$publica = $rsa.ToXmlString($false)
if ((Get-Campo 'ChavePublica') -and (Get-Campo 'ChavePublica') -ne $publica) { throw 'A chave deste PC nao e a mesma do programa publicado.' }
$cs = Set-Campo 'ChavePublica' $publica
$cs = Set-Campo 'Versao' $Versao

try {
  [IO.File]::WriteAllText($fonte, $cs, $utf8)
  & "$PSScriptRoot\compilar.cmd"; if ($LASTEXITCODE) { throw 'A compilacao falhou.' }
  New-Item -ItemType Directory -Force dist | Out-Null
  Copy-Item P2PScreenShare.exe dist\P2PScreenShare.exe -Force
  $hash = (Get-FileHash dist\P2PScreenShare.exe -Algorithm SHA256).Hash.ToLower()
  $assinatura = $rsa.SignData([Text.Encoding]::ASCII.GetBytes("P2PScreenShare|$Versao|$hash"), [Security.Cryptography.HashAlgorithmName]::SHA256, [Security.Cryptography.RSASignaturePadding]::Pss)
  [IO.File]::WriteAllText("$PSScriptRoot\dist\atualizacao.txt", "$Versao`n$hash`n$([Convert]::ToBase64String($assinatura))`n")
} catch { [IO.File]::WriteAllText($fonte, $original, $utf8); throw }
Write-Host "Versao $Versao pronta e assinada."
if ($SemEnviar) { return }

if (-not (git remote)) { git remote add origin "https://github.com/$(Get-Campo 'Repositorio').git" }
git add -A; if ($LASTEXITCODE) { throw 'git add falhou' }
git commit -m "Release v$Versao"; if ($LASTEXITCODE) { throw 'git commit falhou' }
git push -u origin main; if ($LASTEXITCODE) { throw 'O envio falhou. Resolva e rode: git push -u origin main' }
Write-Host "Publicada. Quem tem o programa recebe o aviso em alguns minutos."
