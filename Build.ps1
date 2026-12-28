param(
    [string] $MeitouBin = "$env:LOCALAPPDATA\Meitou\versions\0.55.0",
    [string] $BrutalityBin = "${env:ProgramFiles(x86)}\Steam\steamapps\workshop\content\233860\3838915159"
)

$ErrorActionPreference = 'Stop'
$MeitouBin = (Resolve-Path -LiteralPath $MeitouBin).Path
$BrutalityBin = (Resolve-Path -LiteralPath $BrutalityBin).Path
$client = Get-Item -LiteralPath (Join-Path $MeitouBin 'MeitouClient.dll')
if ([version]$client.VersionInfo.FileVersion -lt [version]'0.55.0.0') {
    throw 'Meitou 0.55.0 or later is required.'
}
$brutality = Get-Content -LiteralPath (Join-Path $BrutalityBin 'meitou.json') -Raw | ConvertFrom-Json
$brutalityVersion = ($brutality.version -split '[-+]', 2)[0]
if ($brutality.id -ne 'dxseba.brutality.stock' -or [version]$brutalityVersion -lt [version]'24.1.3') {
    throw 'Brutality 24.1.3 or later is required.'
}

dotnet build (Join-Path $PSScriptRoot 'verify/VerifyBrutalityLimbCompat.csproj') -c Release --nologo --disable-build-servers "-p:MeitouBin=$MeitouBin"
if ($LASTEXITCODE) { throw "Release build failed with exit code $LASTEXITCODE." }
dotnet (Join-Path $PSScriptRoot 'verify/bin/Release/net11.0/VerifyBrutalityLimbCompat.dll') $MeitouBin $BrutalityBin
if ($LASTEXITCODE) { throw "Verification failed with exit code $LASTEXITCODE." }

$name = 'Brutality Limb Mesh Compatibility'
$stage = Join-Path $PSScriptRoot 'stage'
$folder = Join-Path $stage $name
New-Item -ItemType Directory -Path $folder -Force | Out-Null
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'bin/Release/net11.0/BrutalityLimbCompat.dll') -Destination $folder
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'meitou.json') -Destination $folder

# Empty FCS v16 mod descriptor. Meitou discovers the code mod from the matching folder and descriptor names.
$writer = [IO.BinaryWriter]::new([IO.File]::Create((Join-Path $folder "$name.mod")))
try {
    $writer.Write([int]16)
    $writer.Write([int]1)
    foreach ($value in @('', 'Draws native stumps on Meitou 0.55.0 or later. Enable below Brutality.', 'Brutality.mod', '')) {
        $bytes = [Text.Encoding]::UTF8.GetBytes($value)
        $writer.Write([int]$bytes.Length)
        $writer.Write($bytes)
    }
    $writer.Write([int]1)
    $writer.Write([int]0)
} finally { $writer.Dispose() }

$names = @("$name.mod", 'BrutalityLimbCompat.dll', 'meitou.json')
if (Compare-Object ($names | Sort-Object) ((Get-ChildItem -LiteralPath $folder -Force).Name | Sort-Object)) {
    throw "Unexpected contents in the staging folder: $folder"
}
$zip = Join-Path $stage 'Brutality-Limb-Mesh-Compatibility-0.1.1.zip'
Compress-Archive -LiteralPath $folder -DestinationPath $zip -Force
Get-FileHash -LiteralPath $zip
