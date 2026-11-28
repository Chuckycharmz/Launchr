<#
.SYNOPSIS
    Compile, teste ou publie Launchr.
.DESCRIPTION
    Build   : compile Launchr en Release.
    Test    : exécute les tests (console) de Launchr.Tests.
    Publish : publie un Launchr.exe autonome win-x64 dans artifacts\publish
              et échoue si le dossier contient autre chose que Launchr.exe.
#>
param(
    [ValidateSet('Build', 'Test', 'Publish')]
    [string]$Task = 'Build'
)

$ErrorActionPreference = 'Stop'
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
$env:DOTNET_NOLOGO = '1'
$project = Join-Path $PSScriptRoot 'Launchr\Launchr.csproj'
$tests = Join-Path $PSScriptRoot 'Launchr.Tests\Launchr.Tests.csproj'
$output = Join-Path $PSScriptRoot 'artifacts\publish'

switch ($Task) {
    'Build' {
        & dotnet build $project -c Release --nologo
        if ($LASTEXITCODE -ne 0) { throw 'Compilation échouée.' }
    }
    'Test' {
        & dotnet run --project $tests -c Release
        if ($LASTEXITCODE -ne 0) { throw 'Tests échoués.' }
    }
    'Publish' {
        if (Test-Path $output) { Remove-Item $output -Recurse -Force }
        & dotnet publish $project -c Release -r win-x64 --self-contained true -o $output --nologo
        if ($LASTEXITCODE -ne 0) { throw 'Publication échouée.' }
        $files = @(Get-ChildItem $output -Recurse -Force | Where-Object { -not $_.PSIsContainer })
        $folders = @(Get-ChildItem $output -Recurse -Force -Directory)
        if ($files.Count -ne 1 -or $files[0].Name -ne 'Launchr.exe' -or $folders.Count -ne 0) {
            $found = ($files + $folders | ForEach-Object { $_.FullName.Substring($output.Length + 1) }) -join ', '
            throw "Le dossier de publication doit contenir uniquement Launchr.exe. Trouvé : $found"
        }
        Get-Item (Join-Path $output 'Launchr.exe') | Select-Object FullName, Length
        Get-FileHash (Join-Path $output 'Launchr.exe') -Algorithm SHA256 | Select-Object Algorithm, Hash
    }
}