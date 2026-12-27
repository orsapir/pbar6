param([string] $Log)

$most = 25
$lines = @(Get-Content $Log | ForEach-Object { $_ -replace '^.*(\.(csproj|slnx) |NuGet\.targets\(\d+,\d+\)): ' -replace ' \[[^\[\]]*proj\]$' } | Where-Object { $_.Trim() } | Select-Object -Unique)
$problems = @($lines | Where-Object { $_ -match '\b(error|fehler)\b.*:' })
if ($problems.Count -eq 0) { $problems = $lines }
$problems | Select-Object -First $most
if ($problems.Count -gt $most) { "... and $($problems.Count - $most) more" }
