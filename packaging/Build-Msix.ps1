<#
.SYNOPSIS
    dotnet publish の結果から MSIX を作る。Store へ出すものは署名しない（受け付け後に Microsoft が署名する）。
#>
param(
    [Parameter(Mandatory)][string]$PublishDir,
    [Parameter(Mandatory)][ValidateSet('x64', 'arm64')][string]$Arch,
    [Parameter(Mandatory)][string]$Out,
    # 4桁目は Store が使うので、必ず 0 にする
    [Parameter(Mandatory)][ValidatePattern('^[1-9]\d*\.\d+\.\d+$')][string]$Version,
    [string]$Name = 'paosuke-pk10.WaftLeaf',
    # Store に出すときの値は公開せず、identify.py で差し替える
    [string]$Publisher = 'CN=Placeholder',
    [string]$PublisherDisplayName = 'paosuke-pk10'
)
$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $true

function Find-SdkTool([string]$tool) {
    Get-ChildItem "${env:ProgramFiles(x86)}\Windows Kits\10\bin\10.*\x64\$tool" |
        Sort-Object { [version]$_.Directory.Parent.Name } -Descending | Select-Object -First 1 -ExpandProperty FullName
}

$work = Join-Path ([IO.Path]::GetTempPath()) "waftleaf-msix-$([guid]::NewGuid().ToString('N'))"
$stage = Join-Path $work 'stage'
New-Item -ItemType Directory $stage | Out-Null
try {
    Copy-Item "$PublishDir\*" $stage -Recurse -Exclude *.pdb
    Copy-Item "$PSScriptRoot\Images" $stage -Recurse
    $xml = Get-Content "$PSScriptRoot\AppxManifest.xml" -Raw -Encoding utf8
    $values = @{ NAME = $Name; PUBLISHER = $Publisher; VERSION = "$Version.0"; ARCH = $Arch; PUBLISHER_DISPLAY_NAME = $PublisherDisplayName }
    foreach ($v in $values.GetEnumerator()) { $xml = $xml.Replace("__$($v.Key)__", [Security.SecurityElement]::Escape($v.Value)) }
    [IO.File]::WriteAllText("$stage\AppxManifest.xml", $xml)

    # 大きさや明暗ごとの画像を Windows が選べるよう、索引を作る
    $pri = Find-SdkTool makepri.exe
    & $pri createconfig /cf "$work\priconfig.xml" /dq ja-JP /o | Out-Null
    & $pri new /pr $stage /cf "$work\priconfig.xml" /mn "$stage\AppxManifest.xml" /of "$stage\resources.pri" /o | Out-Null

    New-Item -ItemType Directory (Split-Path $Out) -Force | Out-Null
    & (Find-SdkTool makeappx.exe) pack /d $stage /p $Out /o | Select-Object -Last 2
    '{0}  {1:N1} MB' -f $Out, ((Get-Item $Out).Length / 1MB)
}
finally { Remove-Item $work -Recurse -Force }
