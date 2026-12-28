param(
    [Parameter(Mandatory)]
    [string]$MxuiSourceRoot,
    [string]$Platform = $(if ($IsWindows) { 'WinForms' } elseif ($IsMacOS) { 'macOS' } else { 'GTK3' }),
    [string]$Configuration = 'Release'
)
$ErrorActionPreference = 'Stop'
$source = (Resolve-Path -LiteralPath $MxuiSourceRoot).ProviderPath
if (-not (Test-Path -LiteralPath (Join-Path $source 'Source/Core/Core/Core.csproj') -PathType Leaf)) {
    throw "MxuiSourceRoot must point to an Mxui source checkout: $source"
}

$repo = Split-Path -Parent $PSScriptRoot
$properties = @("-p:MxuiSourceRoot=$source", '--configuration', $Configuration, '--nologo')
foreach ($project in (Get-ChildItem -LiteralPath (Join-Path $repo 'tests') -Directory -Filter '*.Tests')) {
    dotnet test (Join-Path $project.FullName "$($project.Name).csproj") @properties
    if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
}
$sample = Get-ChildItem -LiteralPath (Join-Path $repo 'samples') -Directory | Where-Object Name -Like '*Sample'
dotnet build (Join-Path $sample.FullName "$($sample.Name).csproj") @properties "-p:MxuiPlatform=$Platform"
exit $LASTEXITCODE
