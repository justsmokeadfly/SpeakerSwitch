param(
    [switch]$Preview,
    [switch]$Test
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$dist = Join-Path $root 'dist'
$obj = Join-Path $root 'obj'
$docs = Join-Path $root 'docs'
$null = New-Item -ItemType Directory -Force -Path $obj, $dist
Push-Location -LiteralPath $PSScriptRoot
try {
    $compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
    $common = @('/nologo', '/platform:x64', '/codepage:65001', '/optimize+', '/warnaserror+',
        '/r:System.Drawing.dll', '/r:System.Windows.Forms.dll', 'CoreAudio.cs', 'Switch.cs', 'Language.cs', 'Display.cs')
    & $compiler /out:..\obj\ArtworkBuilder.exe @common ArtworkBuilder.cs
    if ($LASTEXITCODE) { throw 'Artwork build failed' }
    Push-Location -LiteralPath $obj
    try {
        if ($Preview) { & .\ArtworkBuilder.exe $docs } else { & .\ArtworkBuilder.exe }
        if ($LASTEXITCODE) { throw 'Icon generation failed' }
    } finally { Pop-Location }
    $appArgs = @('/win32manifest:app.manifest', '/win32icon:..\obj\SpeakerSwitch.ico', 'Startup.cs', 'Tray.cs', 'Program.cs')
    & $compiler /out:..\dist\SpeakerSwitch.exe /target:winexe @common @appArgs
    if ($LASTEXITCODE) { throw 'Build failed' }
    if ($Test) {
        & $compiler /out:..\obj\SmokeTests.exe /define:TEST /main:SpeakerSwitch.SmokeTests @common @appArgs SmokeTests.cs
        if ($LASTEXITCODE) { throw 'Test build failed' }
        & ..\obj\SmokeTests.exe
        if ($LASTEXITCODE) { throw 'Smoke tests failed' }
    }

    $app = Join-Path $dist 'SpeakerSwitch.exe'
    $archive = Join-Path $dist 'SpeakerSwitch-win-x64.zip'
    $files = @($app)
    foreach ($name in 'SpeakerSwitch Tray.cmd', 'QuickStart.txt', 'QuickStart.ru.txt') {
        $file = Join-Path $dist $name
        Copy-Item -LiteralPath (Join-Path $root $name) -Destination $file -Force
        $files += $file
    }
    Compress-Archive -LiteralPath $files -DestinationPath $archive -Force
    Get-FileHash -LiteralPath $app, $archive -Algorithm SHA256 | ForEach-Object {
        '{0}  {1}' -f $_.Hash.ToLowerInvariant(), (Split-Path -Leaf $_.Path)
    } | Set-Content -LiteralPath (Join-Path $dist 'SHA256SUMS.txt') -Encoding Ascii
    Get-Item -LiteralPath $app, $archive
} finally {
    Pop-Location
}
