<#
.SYNOPSIS
    試験用。使い捨ての証明書で MSIX に署名し、この PC が信頼するようにする。GitHub Actions の中だけで使う。
#>
param([Parameter(Mandatory)][string[]]$Msix, [string]$Publisher = 'CN=WaftLeaf Test')
$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $true
if (-not $env:GITHUB_ACTIONS) { throw '証明書をこの PC に登録するため、GitHub Actions の外では実行しません' }

$cert = New-SelfSignedCertificate -Type Custom -Subject $Publisher -KeyUsage DigitalSignature -CertStoreLocation Cert:\CurrentUser\My `
    -TextExtension '2.5.29.37={text}1.3.6.1.5.5.7.3.3', '2.5.29.19={text}'
$cer = "$env:RUNNER_TEMP\waftleaf.cer"
Export-Certificate -Cert $cert -FilePath $cer | Out-Null
Import-Certificate $cer -CertStoreLocation Cert:\LocalMachine\TrustedPeople | Out-Null
Import-Certificate $cer -CertStoreLocation Cert:\LocalMachine\Root | Out-Null
$signtool = Get-ChildItem "${env:ProgramFiles(x86)}\Windows Kits\10\bin\10.*\x64\signtool.exe" | Select-Object -Last 1 -ExpandProperty FullName
foreach ($m in $Msix) { & $signtool sign /q /fd SHA256 /sha1 $cert.Thumbprint $m }
