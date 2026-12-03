#Requires -Version 7.4
[CmdletBinding()]
param(
    [Parameter(Mandatory)]
    [ValidatePattern('^(0|[1-9][0-9]*)\.(0|[1-9][0-9]*)\.(0|[1-9][0-9]*)\z')]
    [string]$Version,
    [Parameter(Mandatory)]
    [ValidateSet('win-x64', 'linux-x64')]
    [string]$Runtime,
    [Parameter(Mandatory)]
    [ValidatePattern('^10\.0\.(0|[1-9][0-9]*)\z')]
    [string]$RuntimeVersion,
    [string]$OutputDirectory = 'artifacts/desktop-release'
)

$ErrorActionPreference = 'Stop'
$repo = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
$output = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($OutputDirectory)
$windows = $Runtime -eq 'win-x64'
$frontend = if ($windows) { 'Derby.Windows' } else { 'Derby.Linux' }
$app = if ($windows) { 'Derby' } else { 'Derby.Linux' }
$launcher = if ($windows) { 'Derby.exe' } else { 'Derby.Linux' }
$platform = if ($windows) { 'windows-x64' } else { 'linux-x64-preview' }
$extension = if ($windows) { 'zip' } else { 'tar.gz' }
$name = "DERBY-$Version-$platform"
$archive = Join-Path $output "$name.$extension"
$checksum = "$archive.sha256"
if ((Test-Path -LiteralPath $archive) -or (Test-Path -LiteralPath $checksum)) {
    throw "Release outputs already exist for $name. Use a fresh output directory."
}

$work = [IO.Directory]::CreateTempSubdirectory('derby-desktop-release-')
if ($work.Parent.FullName -ne [IO.Path]::TrimEndingDirectorySeparator([IO.Path]::GetTempPath()) -or
    $work.Name -notlike 'derby-desktop-release-*') {
    throw 'Unable to verify the temporary staging directory.'
}
$stage = Join-Path $work.FullName $name
$temporaryArchive = Join-Path $work.FullName "$name.$extension"
Push-Location $repo
try {
    $commit = git rev-parse HEAD
    if ($LASTEXITCODE -ne 0) { throw 'Unable to identify the source commit.' }
    $sourceStatus = git status --porcelain
    if ($LASTEXITCODE -ne 0 -or $sourceStatus) { throw 'Build releases from a clean worktree.' }

    $project = Join-Path $frontend "$frontend.csproj"
    dotnet publish $project -c Release -r $Runtime --self-contained true --nologo -o $stage `
        "-p:Version=$Version" "-p:RuntimeFrameworkVersion=$RuntimeVersion" -p:DebugType=None -p:DebugSymbols=false
    if ($LASTEXITCODE -ne 0) { throw "dotnet publish failed for $Runtime." }

    $roms = @('48.rom', '128-0.rom', '128-1.rom', 'plus2-0.rom', 'plus2-1.rom',
        'plus3-0.rom', 'plus3-1.rom', 'plus3-2.rom', 'plus3-3.rom', 'plusd.rom')
    Copy-Item -LiteralPath ROMs/README.md -Destination (Join-Path $stage 'ROMs/README.md')
    $romRoot = Join-Path $stage 'ROMs'
    foreach ($file in (Get-ChildItem -LiteralPath $romRoot -Recurse -File -Force)) {
        if ([IO.Path]::GetRelativePath($romRoot, $file.FullName) -cnotin ($roms + 'README.md')) {
            throw "Unexpected file in release ROMs: $($file.Name)"
        }
    }
    $required = @($launcher) + @($roms | ForEach-Object { "ROMs/$_" })
    if ($windows) {
        $required += 'Pokes/pokes.json', 'assets/branding/derby-mark.png', 'hostfxr.dll'
        Copy-Item -LiteralPath Pokes/README.md -Destination (Join-Path $stage 'Pokes/README.md')
    } else {
        $required += 'libhostfxr.so'
    }
    foreach ($file in $required) {
        if (!(Test-Path -LiteralPath (Join-Path $stage $file) -PathType Leaf)) {
            throw "Missing release file: $file"
        }
    }

    Copy-Item -LiteralPath LICENSE -Destination $stage
    Copy-Item -LiteralPath docs/DESKTOP_DOWNLOADS.md -Destination (Join-Path $stage 'GETTING_STARTED.md')
    $config = Get-Content -LiteralPath (Join-Path $stage "$app.runtimeconfig.json") -Raw | ConvertFrom-Json
    $frameworks = $config.runtimeOptions.includedFrameworks
    if (!$frameworks -or ($frameworks.version | Where-Object { $_ -ne $RuntimeVersion })) {
        throw "The bundle does not contain the requested .NET $RuntimeVersion runtime."
    }
    $assets = Get-Content -LiteralPath "$frontend/obj/project.assets.json" -Raw | ConvertFrom-Json -AsHashtable
    foreach ($framework in $frameworks) {
        $pack = "$($framework.name).Runtime.$Runtime".ToLowerInvariant()
        $packPath = $assets.packageFolders.Keys | ForEach-Object { Join-Path $_ "$pack/$($framework.version)" } |
            Where-Object { Test-Path -LiteralPath $_ -PathType Container } | Select-Object -First 1
        if (!$packPath) { throw "Runtime pack not found for $($framework.name)." }
        $notices = @(Get-ChildItem -LiteralPath $packPath -File | Where-Object Name -Match '^(LICENSE|THIRD-PARTY-NOTICES)(\.TXT)?$')
        if (!$notices.Count) { throw "Runtime notices not found for $($framework.name)." }
        $noticePath = Join-Path $stage "notices/$($framework.name)"
        [IO.Directory]::CreateDirectory($noticePath) | Out-Null
        $notices | Copy-Item -Destination $noticePath
    }
    [ordered]@{ version = $Version; commit = $commit; runtime = $Runtime; dotnet = $RuntimeVersion; preview = !$windows } |
        ConvertTo-Json | Set-Content -LiteralPath (Join-Path $stage 'BUILD.json') -Encoding utf8

    if ($windows) {
        [IO.Compression.ZipFile]::CreateFromDirectory($stage, $temporaryArchive, [IO.Compression.CompressionLevel]::Optimal, $true)
    } else {
        $stream = [IO.File]::Create($temporaryArchive)
        try {
            $gzip = [IO.Compression.GZipStream]::new($stream, [IO.Compression.CompressionLevel]::Optimal)
            try {
                $tar = [System.Formats.Tar.TarWriter]::new($gzip, $true)
                try {
                    foreach ($file in (Get-ChildItem -LiteralPath $stage -File -Recurse -Force | Sort-Object FullName)) {
                        $relativePath = [IO.Path]::GetRelativePath($stage, $file.FullName).Replace('\', '/')
                        $entry = [System.Formats.Tar.PaxTarEntry]::new([System.Formats.Tar.TarEntryType]::RegularFile, "$name/$relativePath")
                        # Set Unix permissions even when packaging from Windows.
                        $mode = if ($relativePath -eq $launcher) { '755' } else { '644' }
                        $entry.Mode = [IO.UnixFileMode][Convert]::ToInt32($mode, 8)
                        $data = [IO.File]::OpenRead($file.FullName)
                        try {
                            $entry.DataStream = $data
                            $tar.WriteEntry($entry)
                        } finally { $data.Dispose() }
                    }
                } finally { $tar.Dispose() }
            } finally { $gzip.Dispose() }
        } finally { $stream.Dispose() }
    }
    [IO.Directory]::CreateDirectory($output) | Out-Null
    $hash = (Get-FileHash -LiteralPath $temporaryArchive -Algorithm SHA256).Hash.ToLowerInvariant()
    [IO.File]::Move($temporaryArchive, $archive)
    "$hash  $name.$extension" | Set-Content -LiteralPath $checksum -Encoding ascii
    Write-Host "Built $archive"
} finally {
    Pop-Location
    $work.Delete($true)
}
