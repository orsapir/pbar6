param([string] $To = (Join-Path (Split-Path $PSScriptRoot) 'pbar6-for-work'))

Set-StrictMode -Version 2
$ErrorActionPreference = 'Stop'

$root = Split-Path $PSScriptRoot
$list = Join-Path $PSScriptRoot 'packages.txt'

function Invoke-Checked([string] $what, [scriptblock] $work) {
    & $work
    if ($LASTEXITCODE -ne 0) { throw "$what did not work." }
}

function Read-Packages {
    $found = @{}
    foreach ($file in Get-ChildItem $root -Recurse -Filter 'project.assets.json' | Where-Object { $_.FullName -notmatch 'pbar6-for-work' }) {
        $assets = Get-Content $file.FullName -Raw | ConvertFrom-Json
        $folder = @($assets.packageFolders.PSObject.Properties)[0].Name
        foreach ($library in $assets.libraries.PSObject.Properties | Where-Object { $_.Value.type -eq 'package' }) {
            $name, $version = $library.Name -split '/'
            $found["$name $version"] = Join-Path $folder "$($library.Value.path)/$($name.ToLowerInvariant()).$($version.ToLowerInvariant()).nupkg"
        }
    }
    return $found
}

Push-Location $root
try {
    Invoke-Checked 'Restoring the packages' { dotnet restore Pbar6.slnx --verbosity quiet }
    $packages = Read-Packages
    [IO.File]::WriteAllText($list, (($packages.Keys | Sort-Object) -join "`n") + "`n")
    if (git status --porcelain) { throw 'There are changes that are not committed, perhaps the list of packages. Commit them first, because only commits are packed.' }

    if (Test-Path $To) { throw "$To exists already. Delete it or choose another folder with -To." }
    New-Item -ItemType Directory (Join-Path $To 'packages') | Out-Null
    $branch = git rev-parse --abbrev-ref HEAD
    Invoke-Checked 'Packing the code' { git bundle create (Join-Path $To 'pbar6.bundle') $branch --quiet }
    foreach ($package in $packages.Values) { Copy-Item $package (Join-Path $To 'packages') }
    Copy-Item (Join-Path $PSScriptRoot 'README.md') (Join-Path $To 'README.md')
    $sums = Get-ChildItem $To -Recurse -File | ForEach-Object { "$((Get-FileHash $_.FullName -Algorithm SHA256).Hash)  $($_.FullName.Substring($To.Length + 1))" }
    [IO.File]::WriteAllLines((Join-Path $To 'checksums.txt'), [string[]] $sums)
    Compress-Archive -Path (Join-Path $To '*') -DestinationPath "$To.zip" -Force
    Write-Host "Packed $($packages.Count) packages and the branch $branch into $To.zip, $([Math]::Round((Get-Item "$To.zip").Length / 1MB)) MB."
}
finally { Pop-Location }
