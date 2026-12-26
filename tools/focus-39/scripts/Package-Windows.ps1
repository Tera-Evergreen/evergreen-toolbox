#requires -Version 7.4
# Package the committed public Windows app. No credentials, network publishing or user profiles.
[CmdletBinding()]
param([string]$Revision = 'HEAD')
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$commit = git -C $root rev-parse --verify --end-of-options "$Revision^{commit}"
if ($LASTEXITCODE -or $commit -notmatch '^[0-9a-f]{40}$') { throw 'Choose a Git commit or tag.' }

$work = [IO.Directory]::CreateTempSubdirectory('Focus39-Public-')
try {
    $source = Join-Path $work.FullName 'source'
    $snapshot = Join-Path $work.FullName 'tracked.zip'
    $payload = Join-Path $work.FullName 'payload'
    # No loose files, local portraits, build caches or credentials enter the build tree.
    git -C $root archive --format=zip "--output=$snapshot" "$commit" -- src assets
    if ($LASTEXITCODE) { throw 'Could not export the selected source.' }
    [IO.Compression.ZipFile]::ExtractToDirectory($snapshot, $source)
    $project = Join-Path $source 'src/Desktop/Focus39.csproj'
    $version = ([xml](Get-Content -LiteralPath $project -Raw)).Project.PropertyGroup.Version
    if ($version -notmatch '^\d+\.\d+\.\d+$') { throw 'Expected a release version.' }
    $destination = Join-Path $root "dist/Focus39-$version-win-x64.zip"
    if (Test-Path -LiteralPath $destination) { throw "Keep or move the existing ZIP before rebuilding $destination" }

    dotnet publish $project -c Release -r win-x64 --no-self-contained -p:PublishReadyToRun=true "-p:SourceRevisionId=$commit" -o $payload --nologo
    if ($LASTEXITCODE) { throw 'Windows publish failed.' }
    $expected = 'Focus39.exe','Focus39.dll','FocusCore.dll','Focus39.runtimeconfig.json','Focus39.deps.json','Quicksand-OFL.txt'
    $files = Get-ChildItem -LiteralPath $payload -Force
    if (Compare-Object $expected $files.Name -CaseSensitive) { throw 'Unexpected files in the portable build.' }
    if ((Get-Item -LiteralPath "$payload/Focus39.exe").VersionInfo.ProductVersion -cne "$version+$commit") {
        throw 'The app version does not match the requested source.'
    }

    # Verify the bundled portraits, sticker, font, sound and progress icon against the same snapshot.
    $assets = Join-Path $source 'assets'
    $allowed = @{}
    foreach ($asset in Get-ChildItem -LiteralPath $assets,"$assets/scenes","$assets/fonts" -File) {
        if ($asset.Extension -in '.jpg','.png','.ttf','.wav') {
            $name = [IO.Path]::GetRelativePath($assets, $asset.FullName).Replace('\','/').ToLowerInvariant()
            $allowed[$name] = (Get-FileHash -LiteralPath $asset.FullName).Hash
        }
    }
    if ($allowed.Count -ne 11) { throw 'Review the asset list before shipping.' }
    $dll = [Reflection.Assembly]::Load([IO.File]::ReadAllBytes("$payload/Focus39.dll"))
    $reader = [Resources.ResourceReader]::new($dll.GetManifestResourceStream('Focus39.g.resources'))
    try {
        foreach ($item in $reader) {
            if ($item.Key.EndsWith('.baml')) { continue }
            if ($allowed[$item.Key] -ne (Get-FileHash -InputStream $item.Value).Hash) {
                throw "Resource does not match the snapshot: $($item.Key)"
            }
            $allowed.Remove($item.Key)
        }
        if ($allowed.Count) { throw 'Incomplete app resources.' }
    } finally { $reader.Dispose() }

    $packed = Join-Path $work.FullName 'player.zip'
    [IO.Compression.ZipFile]::CreateFromDirectory($payload, $packed)
    $archive = [IO.Compression.ZipFile]::OpenRead($packed)
    try {
        if (Compare-Object $expected $archive.Entries.FullName -CaseSensitive) { throw 'Unexpected ZIP layout.' }
        foreach ($entry in $archive.Entries) {
            $stream = $entry.Open()
            try {
                if ((Get-FileHash -InputStream $stream).Hash -ne (Get-FileHash -LiteralPath "$payload/$($entry.Name)").Hash) {
                    throw "Corrupt ZIP entry: $($entry.Name)"
                }
            } finally { $stream.Dispose() }
        }
    } finally { $archive.Dispose() }
    [void][IO.Directory]::CreateDirectory((Split-Path -Parent $destination))
    [IO.File]::Copy($packed, $destination, $false)
    Get-FileHash -LiteralPath $destination -Algorithm SHA256
} finally {
    # This specific, freshly allocated temporary directory is the only cleanup target.
    if ($work.Parent.FullName -eq [IO.Path]::TrimEndingDirectorySeparator([IO.Path]::GetTempPath()) -and
        $work.Name.StartsWith('Focus39-Public-') -and !$work.LinkType) {
        $work.Delete($true)
    }
}
