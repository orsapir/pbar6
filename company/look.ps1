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
$settingOf = @{
    'Oracle.ManagedDataAccess.Core' = 'OracleDriverVersion'
    'Confluent.Kafka' = 'KafkaClientVersion'
    'librdkafka.redist' = 'KafkaClientVersion'
    'Serilog' = 'SerilogVersion'
    'Serilog.Extensions.Logging' = 'SerilogExtensionsVersion'
    'Serilog.Sinks.Console' = 'SerilogConsoleVersion'
}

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
    $needsLogin = $false
    $answering = @()
    foreach ($line in @($listed.Text -split "`r?`n" | Where-Object { $_ -match '^E' })) {
        $address = $line -replace '^E\w*\s+', ''
        $state = Test-Source $address
        Add-Line "Source $address : $state"
        if ($state -match '40[13]$') { $needsLogin = $true }
        if ($state -notmatch 'not') { $answering += $address }
    }
    if ($answering.Count -eq 0) { Add-Line 'No source can be used, so no package was looked up.'; return }
    $sources = ($answering | ForEach-Object { "--source `"$_`"" }) -join ' '
    $decisions = Read-Decisions
    $wanted = @(Get-Content (Join-Path $PSScriptRoot 'packages.txt') | Where-Object { $_.Trim() } | ForEach-Object {
        $name, $version = $_ -split ' '
        $setting = $settingOf[$name]
        if ($setting -and $decisions[$setting]) { $version = $decisions[$setting] }
        @{ Name = $name; Version = $version; Setting = $setting; Versions = @(); Problem = ''; IsUnreachable = $false }
    })
    Find-Versions @($wanted[0]) $sources
    if ($wanted[0].IsUnreachable) {
        Add-Line "NOT KNOWN: no package was looked up. $($wanted[0].Problem)"
        Add-Line $(if ($needsLogin) { 'The login is missing or wrong. The person adds it, see "Then: Artifactory" in .claude/skills/set-up-company/stages/1-packages.md' } else { 'Is the address right? Open it in a browser.' })
        return
    }
    for ($first = 1; $first -lt $wanted.Count; $first += $searchesAtOnce) {
        Find-Versions @($wanted[$first..([Math]::Min($first + $searchesAtOnce, $wanted.Count) - 1)]) $sources
    }
    foreach ($package in $wanted) { Add-Line "  $($package.Name) $($package.Version): $(Get-Verdict $package)" }
    Show-Choice $wanted
}

function Find-Versions($packages, [string] $sources) {
    foreach ($package in $packages) { $package.Search = Start-Program 'dotnet' "package search $($package.Name) --exact-match --format json $sources" }
    foreach ($package in $packages) { Read-Versions $package }
}

function Read-Decisions {
    $decisions = @{}
    $file = Join-Path $PSScriptRoot 'company.props'
    if (-not (Test-Path $file)) { return $decisions }
    try { $nodes = @(([xml] (Get-Content $file -Raw)).SelectNodes('/Project/PropertyGroup/*')) }
    catch { Add-Line 'company\company.props cannot be read, so it is not right as XML.'; return $decisions }
    foreach ($node in $nodes) { $decisions[$node.LocalName] = $node.InnerText.Trim() }
    return $decisions
}

function Read-Versions($package) {
    $answer = Wait-Program $package.Search 40
    $found = Read-Json $answer.Text
    if ($null -eq $found) { $package.Problem = "$(($answer.Problem -split "`r?`n")[0])"; $package.IsUnreachable = $true; return }
    $places = @(Get-Value $found 'searchResult' | Where-Object { $_ })
    $versions = @($places | ForEach-Object { Get-Value $_ 'packages' } | Where-Object { $_ } | ForEach-Object { Get-Value $_ 'version' } | Where-Object { $_ -match '^\d+(\.\d+){1,3}$' } | Select-Object -Unique)
    $package.Versions = @($versions | Sort-Object { [version] $_ })
    $problems = @(@($found) + $places | ForEach-Object { Get-Value $_ 'problems' } | Where-Object { $_ } | ForEach-Object { Get-Value $_ 'text' })
    if ($versions.Count -eq 0 -and $problems.Count) { $package.Problem = $problems[0] }
    $package.IsUnreachable = $places.Count -gt 0 -and @($places | Where-Object { -not (Get-Value $_ 'problems') }).Count -eq 0
}

function Get-Verdict($package) {
    if ($package.Problem) { return "NOT KNOWN, $($package.Problem)" }
    if ($package.Versions -contains $package.Version) { return 'there' }
    $shown = @($package.Versions | Select-Object -Last $mostVersionsShown) -join ', '
    if ($package.Setting) { return $(if ($shown) { "ANOTHER VERSION, there are $shown" } else { 'MISSING' }) }
    $newer = @($package.Versions | Where-Object { [version] $_ -gt [version] $package.Version })
    if ($newer.Count) { return "there is a newer one that fits, $($newer[0])" }
    return "$(if ($shown) { "only older ones, $shown" } else { 'MISSING' }). ./pbar.cmd check shows if the Oracle driver needs it"
}

function Select-Version([string] $wanted, $versions) {
    $number = ([version] $wanted).Major
    $same = @($versions | Where-Object { ([version] $_).Major -eq $number })
    if ($same.Count) { return $same[-1] }
    $older = @($versions | Where-Object { ([version] $_).Major -lt $number })
    if ($older.Count) { return $older[-1] }
    return $null
}

function Show-Choice($packages) {
    $choices = New-Object System.Collections.Generic.List[string]
    foreach ($setting in @($packages | ForEach-Object { $_.Setting } | Where-Object { $_ } | Select-Object -Unique)) {
        $group = @($packages | Where-Object { $_.Setting -eq $setting })
        if (@($group | Where-Object { $_.Problem -or $_.Versions.Count -eq 0 }).Count) { continue }
        if (@($group | Where-Object { $_.Versions -notcontains $_.Version }).Count -eq 0) { continue }
        $common = @($group[0].Versions | Where-Object { $version = $_; @($group | Where-Object { $_.Versions -notcontains $version }).Count -eq 0 })
        $chosen = Select-Version $group[0].Version $common
        $names = @($group | ForEach-Object { $_.Name }) -join ' and '
        if ($chosen) { $choices.Add("<$setting>$chosen</$setting>") } else { Add-Line "  $names have no old enough version in common. Bring $($group[0].Version) into Artifactory." }
    }
    if ($choices.Count -eq 0) { return }
    if (Test-Path (Join-Path $PSScriptRoot 'company.props')) {
        Add-Line 'Write these lines into company/company.props, inside <PropertyGroup>:'
        foreach ($choice in $choices) { Add-Line "    $choice" }
        return
    }
    Add-Line 'Write this into company/company.props:'
    foreach ($line in @('<Project>', '  <PropertyGroup>') + @($choices | ForEach-Object { "    $_" }) + @('  </PropertyGroup>', '</Project>')) { Add-Line "  $line" }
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
