#!/bin/bash
# At work: only .NET 7, no way to nuget.org, and Claude types what the skills say into Git Bash
set -uo pipefail
T=$(cygpath "$RUNNER_TEMP"); HERE=$PWD/.github/atwork; . "$T/tools.sh"
[ -d "/c/Program Files/dotnet" ] && mv "/c/Program Files/dotnet" "/c/Program Files/dotnet-away"
unset DOTNET_ROOT DOTNET_INSTALL_DIR NUGET_PACKAGES NUGET_FALLBACK_PACKAGES
export PATH="$T/net7:/usr/bin:/mingw64/bin:/c/Program Files/Git/cmd:/c/Windows/System32:/c/Windows:/c/Windows/System32/WindowsPowerShell/v1.0"
export NUGET_PACKAGES; NUGET_PACKAGES=$(cygpath -w "$T/cache-work"); export CLAUDECODE=1
failed=0; all=0
claude_types() { # command, exit code that is right, words that must be in the answer
  local start=$SECONDS; echo; echo "CLAUDE> $1"; eval "$1" > "$T/out.txt" 2>&1; local code=$? size; size=$(wc -c < "$T/out.txt"); all=$((all + size))
  if [ "$size" -gt 5000 ]; then head -c 2500 "$T/out.txt"; echo; echo "   ..."; tail -c 2300 "$T/out.txt"; else cat "$T/out.txt"; fi
  echo "   [exit $code, $((SECONDS - start)) s, $size characters]"
  [ "$code" = "$2" ] && { [ -z "$3" ] || grep -q -- "$3" "$T/out.txt"; } || { echo "   NOT AS EXPECTED: exit $2 and '$3'"; failed=$((failed + 1)); }
}
person_answers() { # what the window must say at the end, and the answers
  local wanted="$1"; shift
  powershell -ExecutionPolicy Bypass -File "$(cygpath -w "$HERE/person.ps1")" -Answers "$(IFS=,; echo "$*")" > "$T/window.txt" 2>&1
  echo "PERSON> answers in the window: $*"; tr -d '\r' < "$T/window.txt" | grep -v '^ *$'
  grep -q -- "$wanted" "$T/window.txt" && grep -q 'the window closed' "$T/window.txt" || { echo "   NOT AS EXPECTED: '$wanted' in the window"; failed=$((failed + 1)); }
}
cd "$T/1-pbar" && git clone -q pbar6.bundle pbar6 --branch main && cd pbar6 && dotnet --version

echo "=================== the setup, from the start"
claude_types 'cp company/templates/facts.md company/facts.md' 0 ''
claude_types 'powershell -ExecutionPolicy Bypass -File company/look.ps1' 0 'pbar6 uses: MISSING'
claude_types 'mkdir -p company/sdk && /c/Windows/System32/tar.exe -xf ../dotnet-sdk-*.zip -C company/sdk' 0 ''
printf '<configuration>\n  <packageSources>\n    <clear />\n    <add key="brought-along" value="../packages" />\n  </packageSources>\n</configuration>\n' > nuget.config
claude_types './pbar.cmd check' 0 'right'
[ -n "${SHORT:-}" ] || claude_types 'company/dotnet.cmd run --project tests/Pbar6.Tests -- --part 1/4' 0 'tests passed'

echo "=================== the person starts the made-up databases in PowerShell"
env -u CLAUDECODE powershell -Command '.\pbar playground 5000' > "$T/playground.log" 2>&1 &
for i in $(seq 1 90); do grep -q READY "$T/playground.log" && break; sleep 2; done; tail -3 "$T/playground.log"
claude_types './pbar.cmd orders-details try' 0 'Nothing was written'

echo "=================== practice, like /pbar:reflow practice"
before=$all
claude_types 'curl -s -d "" http://localhost:9202/playground/lose' 0 ''
claude_types './pbar.cmd orders-missing fields --on practice' 0 ''
claude_types './pbar.cmd orders-missing try --on practice --id 1000 --id 2000 --id 3000 --id 1001' 0 'Nothing was written'
claude_types './pbar.cmd orders-missing rehearse --on practice --from 2026-01-01 --until 2027-01-01' 0 '1 task'
claude_types './pbar.cmd orders-missing run --on practice --from 2026-01-01 --until 2027-01-01 --full --first 1000' 4 'A new window opened'
person_answers 'nothing was started' practice no
claude_types './pbar.cmd orders-missing run --on practice --from 2026-01-01 --until 2027-01-01 --full --first 1000' 4 'with 2 questions'
person_answers 'PASSED' practice YES
claude_types 'cat window.txt' 0 'Changed record 1000'
claude_types './pbar.cmd orders-missing status --on practice' 0 'PASSED'
claude_types './pbar.cmd orders-missing simulate --from 2026-01-01 --until 2027-01-01' 0 'only adds missing records'
claude_types './pbar.cmd orders-missing run --from 2026-01-01 --until 2027-01-01 --full --first 1000' 0 'PASSED'
claude_types './pbar.cmd orders-missing status' 0 'PASSED'
echo "ALL ANSWERS OF THIS PRACTICE TOGETHER: $((all - before)) characters"

echo "=================== the skill test-pbar"
before=$all
claude_types './pbar.cmd test --on laptop' 0 'Nothing was started'
for step in 1 2 3 4 5 6 7 8 9 10; do claude_types "./pbar.cmd test $step --on laptop" 0 'PASSED'; done
claude_types './pbar.cmd test 11 --on laptop' 2 'YOUR DECISION'
claude_types './pbar.cmd test 11 --may-delete --on laptop' 4 'with one question'
person_answers 'made-up records and 1 schedule were deleted, and nothing else' DELETE
claude_types './pbar.cmd test 11 --on laptop' 0 'Nothing is left'
claude_types './pbar.cmd test 1 --on practice' 4 'never runs in production'
echo "ALL ANSWERS OF THIS TEST TOGETHER: $((all - before)) characters"

echo "=================== Artifactory with other versions and a login"
"$PYTHON" "$HERE/artifactory.py" "$(cygpath -w "$T/artifactory")" 8081 or token-of-or > "$T/artifactory.log" 2>&1 &
for i in $(seq 1 40); do curl -s -o /dev/null http://localhost:8081/ && break; sleep 1; done; cat "$T/artifactory.log"
claude_types 'cp company/templates/nuget.config nuget.config' 0 ''
sed -i 's|https://ARTIFACTORY-HOST/artifactory/api/nuget/v3/NUGET-REPOSITORY/index.json" protocolVersion="3"|http://localhost:8081/artifactory/api/nuget/v3/nuget-all/index.json" protocolVersion="3" allowInsecureConnections="true"|' nuget.config; cat nuget.config
claude_types 'powershell -ExecutionPolicy Bypass -File company/look.ps1' 0 'The login is missing or wrong'
rm -rf "$T/cache-work" && find . -name obj -type d -not -path './company/*' -prune -exec rm -rf {} +
claude_types './pbar.cmd check' 1 'NU1301'
[ "$(wc -c < "$T/out.txt")" -lt 1500 ] || { echo "   NOT AS EXPECTED: a short answer"; failed=$((failed + 1)); }
echo "PERSON> the login, in PowerShell"
env -u CLAUDECODE powershell -Command '.\company\dotnet.cmd nuget add source http://localhost:8081/artifactory/api/nuget/v3/nuget-all/index.json --name company --username or --password token-of-or --configfile "$env:APPDATA\NuGet\NuGet.Config" --allow-insecure-connections'
claude_types 'powershell -ExecutionPolicy Bypass -File company/look.ps1' 0 'Write this into company/company.props'
sed -n '/^Write this into/,/<\/Project>/p' company/found.txt | tail -n +2 | tr -d '\r' > company/company.props; echo "--- company.props, copied from the answer"; cat company/company.props
rm -rf "$T/cache-work" && find . -name obj -type d -not -path './company/*' -prune -exec rm -rf {} +
claude_types './pbar.cmd check' 0 'right'
claude_types 'powershell -ExecutionPolicy Bypass -File company/look.ps1' 0 'Oracle.ManagedDataAccess.Core 23.7.0: there'
grep -q 'only older ones, 8.0.0. ./pbar.cmd check shows' "$T/out.txt" || { echo '   NOT AS EXPECTED: that the build decides'; failed=$((failed + 1)); }
claude_types 'company/dotnet.cmd run --project tests/Pbar6.Tests -- "Claude"' 0 'tests passed'
! grep -q NU1603 "$T/out.txt" || { echo '   NOT AS EXPECTED: no warning about a newer package'; failed=$((failed + 1)); }
claude_types './pbar.cmd orders-details run --from 2026-01-01 --until 2027-01-01 --full --first 100' 0 'PASSED'
ls "$T/cache-work" | tr '\n' ' '

echo "=================== the real Claude Code, with the permission file"
export CLAUDE_CONFIG_DIR; mkdir -p "$T/claude-home"; CLAUDE_CONFIG_DIR=$(cygpath -w "$T/claude-home")
"$PYTHON" - "$PWD" "$(cygpath -w "$PWD")" "$(cygpath -m "$PWD")" "$(cygpath -w "$T/claude-home/.claude.json")" <<'PY'
import json, sys
json.dump({"hasCompletedOnboarding": True, "projects": {path: {"hasTrustDialogAccepted": True} for path in sys.argv[1:4]}}, open(sys.argv[4], "w"))
PY
"$PYTHON" "$HERE/typist.py" "$(cygpath -w "$HERE/permissions.json")" "$(cygpath -w "$T/results.json")" 18577 > "$T/typist.log" 2>&1 &
sleep 2
env -u CLAUDECODE PATH="$PATH:$NODE_FOLDER:$NPM_FOLDER" ANTHROPIC_BASE_URL=http://127.0.0.1:18577 ANTHROPIC_AUTH_TOKEN=x ANTHROPIC_MODEL=x ANTHROPIC_SMALL_FAST_MODEL=x CLAUDE_CODE_DISABLE_NONESSENTIAL_TRAFFIC=1 DISABLE_AUTOUPDATER=1 timeout 1500 claude -p "Go on" --max-turns 60 < /dev/null 2>&1 | tail -3
"$PYTHON" - "$(cygpath -w "$T/results.json")" <<'PY' || failed=$((failed + 1))
import json, sys
wrong = 0
for n, r in enumerate(json.load(open(sys.argv[1], encoding="utf-8"))):
    text = r["text"] or "NO ANSWER"
    asks = "requires approval" in text or "requested permissions" in text
    right = asks == (n >= 13) and text != "NO ANSWER"; wrong += not right
    print("ok   " if right else "WRONG", "ASKS" if asks else "RUNS", r["command"][:90].ljust(92), text[:110].replace("\n", " | "))
print("tools:", json.load(open(sys.argv[1] + ".tools")))
sys.exit(1 if wrong else 0)
PY
echo; echo "NOT AS EXPECTED: $failed"; [ "$failed" = 0 ]
