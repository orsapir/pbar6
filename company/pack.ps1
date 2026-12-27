param([string] $To = (Join-Path (Split-Path $PSScriptRoot) 'pbar6-for-work'), [switch] $WithSdk)

Set-StrictMode -Version 2
$ErrorActionPreference = 'Stop'

$root = Split-Path $PSScriptRoot
$list = Join-Path $PSScriptRoot 'packages.txt'

function Invoke-Checked([string] $what, [scriptblock] $work) {
    & $work
    if ($LASTEXITCODE -ne 0) { throw "$what did not work." }
}

function Save-Sdk([string] $folder) {
    $version = (dotnet --version).Trim()
    New-Item -ItemType Directory $folder | Out-Null
    [Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12
    $ProgressPreference = 'SilentlyContinue'
    Invoke-WebRequest "https://builds.dotnet.microsoft.com/dotnet/Sdk/$version/dotnet-sdk-$version-win-x64.zip" -OutFile (Join-Path $folder "dotnet-sdk-$version-win-x64.zip") -UseBasicParsing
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

$folderWithoutPackages = Join-Path ([IO.Path]::GetTempPath()) "pbar6-$([Guid]::NewGuid().ToString('N'))"
New-Item -ItemType Directory $folderWithoutPackages | Out-Null
$env:NUGET_FALLBACK_PACKAGES = $folderWithoutPackages

Push-Location $root
try {
    if (git status --porcelain) { throw 'There are changes that are not committed. Commit them first, because only commits are packed.' }

    Invoke-Checked 'Restoring the packages for .NET 8' { dotnet restore Pbar6.slnx --verbosity quiet '-p:TargetFramework=net8.0' '-p:SerilogExtensionsVersion=8.0.0' }
    $files = @((Read-Packages).Values)
    Invoke-Checked 'Restoring the packages for .NET 10' { dotnet restore Pbar6.slnx --verbosity quiet '-p:TargetFramework=net10.0' '-p:SerilogExtensionsVersion=10.0.0' }
    $packages = Read-Packages
    $files += $packages.Values
    [IO.File]::WriteAllText($list, (($packages.Keys | Sort-Object) -join "`n") + "`n")
    if (git status --porcelain) { Write-Host 'The list of packages has changed. Commit company/packages.txt when you can. Everything that is needed is packed anyway.' }
    Invoke-Checked 'Restoring the packages for the .NET of this computer' { dotnet restore Pbar6.slnx --verbosity quiet }
    $files = @($files + @((Read-Packages).Values) | Sort-Object -Unique)

    if (Test-Path $To) { throw "$To exists already. Delete it or choose another folder with -To." }
    New-Item -ItemType Directory (Join-Path $To 'packages') | Out-Null
    $branch = git rev-parse --abbrev-ref HEAD
    Invoke-Checked 'Packing the code' { git bundle create (Join-Path $To 'pbar6.bundle') $branch --quiet }
    foreach ($file in $files) { Copy-Item $file (Join-Path $To 'packages') }
    if ($WithSdk) { Save-Sdk (Join-Path $To 'sdk') }
    Copy-Item (Join-Path $PSScriptRoot 'README.md') (Join-Path $To 'README.md')
    $sums = Get-ChildItem $To -Recurse -File | ForEach-Object { "$((Get-FileHash $_.FullName -Algorithm SHA256).Hash)  $($_.FullName.Substring($To.Length + 1))" }
    [IO.File]::WriteAllLines((Join-Path $To 'checksums.txt'), [string[]] $sums)
    Compress-Archive -Path (Join-Path $To '*') -DestinationPath "$To.zip" -Force
    Write-Host "Packed $($files.Count) packages and the branch $branch into $To.zip, $([Math]::Round((Get-Item "$To.zip").Length / 1MB)) MB."
}
finally { Pop-Location; Remove-Item $folderWithoutPackages -Recurse; $env:NUGET_FALLBACK_PACKAGES = $null }
