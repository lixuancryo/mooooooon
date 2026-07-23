param(
    [string]$GameDir = "D:\Steam\steamapps\common\Dyson Sphere Program",
    [string]$BepInExCoreDir = ""
)

$ErrorActionPreference = "Stop"

if ([string]::IsNullOrWhiteSpace($BepInExCoreDir)) {
    $profileCore = Join-Path $env:APPDATA "r2modmanPlus-local\DysonSphereProgram\profiles\Default\BepInEx\core"
    $fallbackCore = Join-Path $PSScriptRoot "..\.tools\BepInEx_x64_5.4.19.0\BepInEx\core"
    $BepInExCoreDir = if (Test-Path -LiteralPath (Join-Path $profileCore "BepInEx.dll")) {
        $profileCore
    } else {
        $fallbackCore
    }
}

$projectPath = Join-Path $PSScriptRoot "DSPNestedMoons.csproj"
$testProjectPath = Join-Path $PSScriptRoot "tests\DSPNestedMoons.Tests.csproj"
$testExecutable = Join-Path $PSScriptRoot "tests\bin\Release\net46\DSPNestedMoons.Tests.exe"
$outputDll = Join-Path $PSScriptRoot "bin\Release\net46\DSPNestedMoons.dll"
$manifestPath = Join-Path $PSScriptRoot "thunderstore\manifest.json"
$packageVersion = (Get-Content -LiteralPath $manifestPath -Raw -Encoding UTF8 | ConvertFrom-Json).version_number
$distDir = Join-Path $PSScriptRoot "dist"
$packageDir = Join-Path $distDir "package"
$zipPath = Join-Path $distDir "mooooooon-$packageVersion.zip"

& dotnet build $testProjectPath -c Release --no-incremental
if ($LASTEXITCODE -ne 0) {
    throw "Layout test build failed with exit code $LASTEXITCODE."
}

& $testExecutable
if ($LASTEXITCODE -ne 0) {
    throw "Layout tests failed with exit code $LASTEXITCODE."
}

& dotnet build $projectPath -c Release --no-incremental "-p:GameDir=$GameDir" "-p:BepInExCoreDir=$BepInExCoreDir"
if ($LASTEXITCODE -ne 0) {
    throw "Build failed with exit code $LASTEXITCODE."
}

if (Test-Path -LiteralPath $distDir) {
    $resolvedDist = (Resolve-Path -LiteralPath $distDir).Path
    $resolvedProject = (Resolve-Path -LiteralPath $PSScriptRoot).Path
    if (!$resolvedDist.StartsWith($resolvedProject, [System.StringComparison]::OrdinalIgnoreCase)) {
        throw "Refusing to clear a dist directory outside the project."
    }
    Remove-Item -LiteralPath $distDir -Recurse -Force
}

New-Item -ItemType Directory -Path $packageDir -Force | Out-Null
Copy-Item -LiteralPath $outputDll -Destination $packageDir
Copy-Item -LiteralPath $manifestPath -Destination $packageDir
Copy-Item -LiteralPath (Join-Path $PSScriptRoot "thunderstore\icon.png") -Destination $packageDir
Copy-Item -LiteralPath (Join-Path $PSScriptRoot "README.md") -Destination $packageDir
Copy-Item -LiteralPath (Join-Path $PSScriptRoot "CHANGELOG.md") -Destination $packageDir

Compress-Archive -Path (Join-Path $packageDir "*") -DestinationPath $zipPath -CompressionLevel Optimal

Write-Host "Built: $outputDll"
Write-Host "Package: $zipPath"
