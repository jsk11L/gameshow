param(
    [string]$SourceDirectory = $PSScriptRoot,
    [string]$OutputDirectory = (Join-Path ([Environment]::GetFolderPath('LocalApplicationData')) ('GameShowDemo\builds\' + [Guid]::NewGuid().ToString('N'))),
    [string]$CatalogPath = (Join-Path $PSScriptRoot 'demo\catalogo.demo.txt')
)
$ErrorActionPreference = 'Stop'
$framework = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$wpf = Join-Path $framework 'WPF'
$output = [IO.Path]::GetFullPath($OutputDirectory)
$source = [IO.Path]::GetFullPath($SourceDirectory).TrimEnd('\')
if ($output.Equals($source, [StringComparison]::OrdinalIgnoreCase) -or $output.StartsWith($source + '\', [StringComparison]::OrdinalIgnoreCase)) { throw 'Choose a new output directory outside the source tree.' }
if (Test-Path -LiteralPath $output) { throw 'Choose a new output directory; existing builds are never overwritten.' }
if (!(Test-Path -LiteralPath $CatalogPath -PathType Leaf)) { throw 'Catalog file not found. The default is the included synthetic demo catalog.' }
if (!(Test-Path -LiteralPath (Join-Path $framework 'csc.exe') -PathType Leaf)) { throw 'The Windows .NET Framework C# compiler is required.' }
New-Item -ItemType Directory -Path $output -Force | Out-Null
$references = 'WindowsBase','PresentationCore','PresentationFramework','UIAutomationProvider','UIAutomationTypes' |
    ForEach-Object { '/reference:' + (Join-Path $wpf "$_.dll") }
$references += '/reference:' + (Join-Path $framework 'System.Xaml.dll')
$references += '/reference:' + (Join-Path $framework 'System.Windows.Forms.dll')
$references += '/reference:' + (Join-Path $framework 'System.Drawing.dll')
& (Join-Path $framework 'csc.exe') /nologo /target:winexe /codepage:65001 "/out:$output\GameShow.IconBuilder.exe" (Join-Path $SourceDirectory 'IconBuilder.cs')
if ($LASTEXITCODE) { throw 'Icon builder compilation failed.' }
& "$output\GameShow.IconBuilder.exe" "$output\GameShow.ico"
if ($LASTEXITCODE) { throw 'Original icon generation failed.' }
$sources = 'Catalog.cs','Artwork.cs','UI.cs','Music.cs','Session.cs','Details.cs','Selection.cs','Playtime.cs' | ForEach-Object { Join-Path $SourceDirectory $_ }
& (Join-Path $framework 'csc.exe') /nologo /target:winexe /platform:anycpu /optimize+ /codepage:65001 "/out:$output\GameShow.exe" "/win32icon:$output\GameShow.ico" "/resource:$output\GameShow.ico,GameShow.Icon" @references @sources
if ($LASTEXITCODE) { throw "Launcher compilation failed ($LASTEXITCODE)." }
$testSources = @($sources) + @('Tests.cs','RuntimeFixtures.cs' | ForEach-Object { Join-Path $SourceDirectory $_ })
& (Join-Path $framework 'csc.exe') /nologo /target:exe /main:GameShow.Tests /platform:anycpu /optimize+ /codepage:65001 "/out:$output\GameShow.Tests.exe" "/resource:$output\GameShow.ico,GameShow.Icon" @references @testSources
if ($LASTEXITCODE) { throw "Headless test compilation failed ($LASTEXITCODE)." }
& (Join-Path $framework 'csc.exe') /nologo /target:winexe /platform:anycpu /optimize+ /codepage:65001 "/out:$output\GameShow.ProcessFixture.exe" (Join-Path $SourceDirectory 'ProcessFixture.cs')
if ($LASTEXITCODE) { throw "Process fixture compilation failed ($LASTEXITCODE)." }
Copy-Item -LiteralPath $CatalogPath -Destination (Join-Path $output 'catalogo.txt')
Write-Output "Built GameShow and headless tests in $output. Nothing was launched."
