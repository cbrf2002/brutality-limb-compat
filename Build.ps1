param(
    [string] $MeitouBin = "$env:LOCALAPPDATA\Meitou\versions\0.53.0",
    [string] $BrutalityBin = "${env:ProgramFiles(x86)}\Steam\steamapps\workshop\content\233860\3838915159"
)

$ErrorActionPreference = 'Stop'
$MeitouBin = (Resolve-Path -LiteralPath $MeitouBin).Path
$BrutalityBin = (Resolve-Path -LiteralPath $BrutalityBin).Path
$expected = @{
    (Join-Path $MeitouBin 'MeitouClient.dll') = 'C86AA63D7366606CD55073ACA0134F456F498C2FB40CDF7C9D4A0542941F718F'
    (Join-Path $MeitouBin 'Meitou.Core.dll') = '096E00F287BC70E02D50E7F3408F35A8C8392FEE82E470972DD85A62100C529A'
    (Join-Path $MeitouBin 'Meitou.Data.dll') = 'DED4F1CA44EFEC771FD06B61A567F83B8D663A25849F4AFA8245846D02F6A6C4'
    (Join-Path $MeitouBin 'Meitou.Simulation.dll') = '5DEEEED3ACFEADFA3D599FA948E2491E00E96429BF98B676DF1492E8A3287501'
    (Join-Path $MeitouBin '0Harmony.dll') = '8C91FCA602D5D5B98BB6002B5092FCD6CD0A64DC5E91F267FEC58BC6C9D2BA88'
    (Join-Path $BrutalityBin 'Brutality.dll') = 'EBE4636479AA8456EDBAA9DC13294784272EADB18BFD90C62978C7C9B4B54AAD'
}
foreach ($file in $expected.Keys) {
    if ((Get-FileHash -LiteralPath $file).Hash -ne $expected[$file]) {
        throw "Unexpected dependency build: $file"
    }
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
    foreach ($value in @('', 'Draws native stumps on Meitou 0.53.0. Enable below Brutality.', 'Brutality.mod', '')) {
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
$zip = Join-Path $stage 'Brutality-Limb-Mesh-Compatibility-0.1.0.zip'
Compress-Archive -LiteralPath $folder -DestinationPath $zip -Force
Get-FileHash -LiteralPath $zip
