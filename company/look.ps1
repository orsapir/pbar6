param(
    [string[]] $Repositories = @(),
    [string] $Report = (Join-Path $PSScriptRoot 'found.txt')
)

Set-StrictMode -Version 2
$ErrorActionPreference = 'Stop'
$env:DOTNET_CLI_UI_LANGUAGE = 'en'
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
$env:DOTNET_NOLOGO = '1'

$root = Split-Path $PSScriptRoot
$ownSdk = Join-Path $PSScriptRoot 'sdk'
if (Test-Path (Join-Path $ownSdk 'dotnet.exe')) {
    $env:DOTNET_ROOT = $ownSdk
    $env:PATH = "$ownSdk;$env:PATH"
}
$lines = New-Object System.Collections.Generic.List[string]
$mostVersionsShown = 6
$searchesAtOnce = 4
$interestingPackages = 'Oracle\.|Confluent|librdkafka|Serilog|Elastic|NEST|KafkaFlow'

function Hide-Secret([string] $text) {
    $text = $text -replace '://[^/@\s"'']+@', '://***@'
    $text -replace '(?i)((password|passwd|pwd|pword|token|api_?key|secret|credential)["'']?\s*[:=]\s*)("[^"]*"|''[^'']*''|[^\s;,]+)', '$1***'
}

function Add-Line([string] $text) {
    $safe = Hide-Secret $text
    $lines.Add($safe)
    Write-Host $safe
}

function Add-Part([string] $title) {
    Add-Line ''
    Add-Line "== $title"
}

function Start-Program([string] $name, [string] $arguments) {
    $command = Get-Command $name -CommandType Application -ErrorAction SilentlyContinue | Select-Object -First 1
    if ($null -eq $command) { return $null }
    $start = New-Object System.Diagnostics.ProcessStartInfo
    $start.FileName = $command.Source
    $start.Arguments = $arguments
    $start.WorkingDirectory = $root
    $start.UseShellExecute = $false
    $start.CreateNoWindow = $true
    $start.RedirectStandardInput = $true
    $start.RedirectStandardOutput = $true
    $start.RedirectStandardError = $true
    $process = [System.Diagnostics.Process]::Start($start)
    $process.StandardInput.Close()
    return @{ Process = $process; Output = $process.StandardOutput.ReadToEndAsync(); Problem = $process.StandardError.ReadToEndAsync() }
}

function Wait-Program($started, [int] $seconds) {
    if ($null -eq $started) { return @{ Works = $false; Text = ''; Problem = 'is not installed' } }
    if (-not $started.Process.WaitForExit($seconds * 1000)) {
        try { $started.Process.Kill() } catch { }
        return @{ Works = $false; Text = ''; Problem = "gave no answer in $seconds seconds" }
    }
    return @{ Works = $started.Process.ExitCode -eq 0; Text = $started.Output.Result.Trim(); Problem = $started.Problem.Result.Trim() }
}

function Invoke-Program([string] $name, [string] $arguments, [int] $seconds = 20) {
    Wait-Program (Start-Program $name $arguments) $seconds
}

function Add-Answer([string] $title, $answer) {
    if (-not $answer.Works) {
        $reason = if ($answer.Problem) { $answer.Problem } else { $answer.Text }
        Add-Line "${title}: NO ANSWER, $(($reason -split "`r?`n")[0])"
        return
    }
    $texts = @($answer.Text -split "`r?`n" | Where-Object { $_.Trim() })
    if ($texts.Count -le 1) { Add-Line "${title}: $($texts -join '')"; return }
    Add-Line "${title}:"
    foreach ($text in $texts) { Add-Line "  $text" }
}

function Read-Json([string] $text) {
    try { return $text | ConvertFrom-Json } catch { return $null }
}

function Get-Value($item, [string] $path) {
    foreach ($name in $path -split '\.') {
        if ($null -eq $item) { return $null }
        $property = $item.PSObject.Properties[$name]
        if ($null -eq $property) { return $null }
        $item = $property.Value
    }
    return $item
}

function Test-Source([string] $address) {
    if ($address -notmatch '^https?://') { return $(if (Test-Path $address) { 'a folder that exists' } else { 'a folder that does not exist' }) }
    try {
        [Net.ServicePointManager]::SecurityProtocol = [Net.ServicePointManager]::SecurityProtocol -bor [Net.SecurityProtocolType]::Tls12
        Invoke-WebRequest -Uri $address -UseBasicParsing -TimeoutSec 8 -UseDefaultCredentials | Out-Null
        return 'answers'
    } catch {
        $response = Get-Value $_.Exception 'Response'
        if ($null -eq $response) { return "DOES NOT ANSWER, $($_.Exception.Message)" }
        return "answers with $([int] $response.StatusCode)"
    }
}

function Show-Computer {
    Add-Part 'This computer'
    Add-Line "Windows: $([Environment]::OSVersion.Version), PowerShell $($PSVersionTable.PSVersion)"
    foreach ($tool in @('git --version', 'helm version --short', 'oc version --client', 'docker --version', 'podman --version', 'glab --version')) {
        $name, $arguments = $tool -split ' ', 2
        Add-Answer $name (Invoke-Program $name $arguments 10)
    }
    Add-Answer 'Git servers' (Invoke-Program 'git' 'remote -v' 10)
}

function Show-Sdk {
    Add-Part '.NET'
    Add-Answer 'SDKs' (Invoke-Program 'dotnet' '--list-sdks')
    $chosen = Invoke-Program 'dotnet' '--version'
    $isRight = $chosen.Works -and $chosen.Text -match '^([89]|[1-9]\d)\.'
    Add-Line $(if ($isRight) { "pbar6 uses: $($chosen.Text)" } else { 'pbar6 uses: MISSING, it needs the .NET SDK 8 or newer. See .claude/skills/set-up-company/stages/1-packages.md' })
    return $isRight
}

function Show-Packages {
    Add-Part 'NuGet'
    $listed = Invoke-Program 'dotnet' 'nuget list source --format Short'
    $answering = @()
    foreach ($line in @($listed.Text -split "`r?`n" | Where-Object { $_ -match '^E' })) {
        $address = $line -replace '^E\w*\s+', ''
        $state = Test-Source $address
        Add-Line "Source $address : $state"
        if ($state -notmatch 'not') { $answering += $address }
    }
    if ($answering.Count -eq 0) { Add-Line 'No source can be used, so no package was looked up.'; return }
    $sources = ($answering | ForEach-Object { "--source `"$_`"" }) -join ' '
    $wanted = @(Get-Content (Join-Path $PSScriptRoot 'packages.txt') | Where-Object { $_.Trim() })
    for ($first = 0; $first -lt $wanted.Count; $first += $searchesAtOnce) {
        $last = [Math]::Min($first + $searchesAtOnce, $wanted.Count) - 1
        $started = @($wanted[$first..$last] | ForEach-Object {
            $name, $version = $_ -split ' '
            @{ Name = $name; Version = $version; Search = Start-Program 'dotnet' "package search $name --exact-match --format json $sources" }
        })
        foreach ($search in $started) { Add-Line "  $($search.Name) $($search.Version): $(Get-Verdict $search)" }
    }
}

function Get-Verdict($search) {
    $answer = Wait-Program $search.Search 40
    $found = Read-Json $answer.Text
    if ($null -eq $found) { return "NOT KNOWN, $(($answer.Problem -split "`r?`n")[0])" }
    $versions = @(Get-Value $found 'searchResult' | ForEach-Object { Get-Value $_ 'packages' } | Where-Object { $_ } | ForEach-Object { Get-Value $_ 'version' } | Select-Object -Unique)
    if ($versions -contains $search.Version) { return 'there' }
    $problems = @(Get-Value $found 'problems' | Where-Object { $_ } | ForEach-Object { Get-Value $_ 'text' })
    if ($versions.Count -eq 0) { return $(if ($problems.Count) { "NOT KNOWN, $($problems[0])" } else { 'MISSING' }) }
    return "ANOTHER VERSION, there are $(@($versions | Select-Object -Last $mostVersionsShown) -join ', ')"
}

function Show-OpenShift {
    Add-Part 'OpenShift'
    $person = Invoke-Program 'oc' 'whoami --request-timeout=8s' 12
    if (-not $person.Works) { Add-Answer 'Logged in' $person; Add-Line 'A person has to log in with oc first. Then start this again.'; return }
    Add-Answer 'Server' (Invoke-Program 'oc' 'whoami --show-server')
    Add-Answer 'Versions' (Invoke-Program 'oc' 'version --request-timeout=8s')
    Add-Answer 'Project now' (Invoke-Program 'oc' 'project -q')
    Add-Answer 'All projects' (Invoke-Program 'oc' 'projects -q --request-timeout=8s')
    foreach ($kind in 'deployments.apps', 'jobs.batch', 'secrets', 'configmaps', 'services', 'routes.route.openshift.io', 'builds.build.openshift.io') {
        $answer = Invoke-Program 'oc' "auth can-i create $kind --request-timeout=8s"
        Add-Line "May create ${kind}: $(if ($answer.Text) { $answer.Text } else { $answer.Problem })"
    }
    Add-Answer 'Secrets, only names and types' (Invoke-Program 'oc' 'get secrets --request-timeout=8s --no-headers -o custom-columns=NAME:.metadata.name,TYPE:.type')
    Add-Answer 'Web addresses' (Invoke-Program 'oc' 'get routes --request-timeout=8s --no-headers -o custom-columns=HOST:.spec.host')
    Add-Answer 'Image streams' (Invoke-Program 'oc' 'get imagestreams --request-timeout=8s --no-headers -o custom-columns=NAME:.metadata.name,FROM:.status.dockerImageRepository')
    Show-Limits
    Show-Habits
}

function Show-Limits {
    foreach ($kind in 'resourcequota', 'limitrange') {
        $answer = Invoke-Program 'oc' "get $kind --request-timeout=8s -o json"
        $items = Get-Value (Read-Json $answer.Text) 'items'
        if (-not $answer.Works) { Add-Answer $kind $answer; continue }
        if (@($items).Count -eq 0) { Add-Line "${kind}: none"; continue }
        foreach ($item in @($items)) { Add-Line "${kind} $(Get-Value $item 'metadata.name'): $((Get-Value $item 'spec') | ConvertTo-Json -Depth 6 -Compress)" }
    }
}

function Show-Habits {
    $answer = Invoke-Program 'oc' 'get deployments,statefulsets,cronjobs --request-timeout=15s -o json' 25
    $items = @(Get-Value (Read-Json $answer.Text) 'items' | Where-Object { $_ })
    if (-not $answer.Works) { Add-Answer 'What runs there' $answer; return }
    $pods = @($items | ForEach-Object {
        $template = Get-Value $_ 'spec.template'
        if ($null -eq $template) { $template = Get-Value $_ 'spec.jobTemplate.spec.template' }
        $template
    } | Where-Object { $_ })
    Add-Line "What $($pods.Count) workloads of this project use:"
    $containers = @($pods | ForEach-Object { Get-Value $_ 'spec.containers' } | Where-Object { $_ })
    Add-Distinct 'image' ($containers | ForEach-Object { Get-Value $_ 'image' })
    Add-Distinct 'name of an environment variable' ($containers | ForEach-Object { Get-Value $_ 'env' } | Where-Object { $_ } | ForEach-Object { Get-Value $_ 'name' })
    foreach ($field in 'imagePullSecrets', 'serviceAccountName', 'nodeSelector', 'tolerations', 'priorityClassName', 'hostAliases') {
        Add-Distinct $field ($pods | ForEach-Object { Get-Value $_ "spec.$field" } | Where-Object { $_ } | ForEach-Object { $_ | ConvertTo-Json -Depth 6 -Compress })
    }
    foreach ($field in 'labels', 'annotations') {
        Add-Distinct "$field of the pods" ($pods | ForEach-Object { Get-Value $_ "metadata.$field" } | Where-Object { $_ } | ForEach-Object { $_.PSObject.Properties } | ForEach-Object { "$($_.Name)=$($_.Value)" })
    }
    Add-Distinct 'labels of the workloads' ($items | ForEach-Object { Get-Value $_ 'metadata.labels' } | Where-Object { $_ } | ForEach-Object { $_.PSObject.Properties } | ForEach-Object { "$($_.Name)=$($_.Value)" })
}

function Add-Distinct([string] $title, $values) {
    $groups = @($values | Where-Object { $_ } | Group-Object | Sort-Object Count -Descending | Select-Object -First 15)
    foreach ($group in $groups) { Add-Line "  $title ($($group.Count) times): $($group.Name)" }
}

function Show-Repository([string] $path) {
    Add-Part "How $path does it"
    if (-not (Test-Path $path)) { Add-Line 'This folder does not exist.'; return }
    $files = @(Get-ChildItem $path -Recurse -File -Force -ErrorAction SilentlyContinue | Where-Object { $_.FullName -notmatch '[\\/](bin|obj|node_modules|\.git|packages)[\\/]' })
    foreach ($file in $files) {
        $found = @(Find-Habit $file)
        if ($found.Count -eq 0) { continue }
        Add-Line $file.FullName.Substring((Resolve-Path $path).Path.Length).TrimStart('\', '/')
        foreach ($line in ($found | Select-Object -Unique)) { Add-Line "  $line" }
    }
}

function Find-Habit($file) {
    if ($file.Name -eq 'nuget.config') {
        try {
            $sources = ([xml] (Get-Content $file.FullName -Raw)).SelectNodes('/configuration/packageSources/add')
            return @($sources | ForEach-Object { "source $($_.GetAttribute('key')): $($_.GetAttribute('value'))" })
        } catch { return 'a package source file that cannot be read' }
    }
    $pattern = switch -Regex ($file.Name) {
        '^(Dockerfile|Containerfile)|\.Dockerfile$' { '^\s*(FROM|USER|ARG)\s'; break }
        '^\.gitlab-ci\.ya?ml$|gitlab.*\.ya?ml$' { '^\s*-?\s*(image|include|project|file|ref|local|template|component|tags|extends|stages?)\s*:|^\s*-\s+\S*(runner|docker|windows|linux|shell)\S*\s*$'; break }
        '^values.*\.ya?ml$' { '^\s*-?\s*(image|registry|repository|tag|host|imagePullSecrets?|nodeSelector|storageClass\w*)\s*:'; break }
        '^global\.json$' { '"version"'; break }
        '\.(csproj|props)$' { "<TargetFramework|<(PackageReference|PackageVersion)[^>]*($interestingPackages)"; break }
        default { return }
    }
    Get-Content $file.FullName | Where-Object { $_ -match $pattern } | ForEach-Object { $_.Trim() }
}

Show-Computer
if (Show-Sdk) { Show-Packages }
Show-OpenShift
foreach ($repository in $Repositories) { Show-Repository $repository }
[IO.File]::WriteAllLines($Report, $lines)
Write-Host ''
Write-Host "Saved in $Report. Nothing was changed, and passwords are not shown."
