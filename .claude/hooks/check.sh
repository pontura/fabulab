#!/usr/bin/env bash
# Stop hook: before Claude finishes a turn, compile what changed.
# - .cs files under Assets/scripts changed -> dotnet build of Assembly-CSharp
# - .ts/.tsx under web/client/src or web/admin/src changed -> tsc of that site
# Exit 2 with the errors on stderr makes Claude fix them before answering.
# Only files modified since the last successful check count, so old
# uncommitted changes do not trigger a build on every turn.

cd "${CLAUDE_PROJECT_DIR:-.}" || exit 0

TMP_DIR="$(cygpath -m "${TEMP:-/tmp}" 2>/dev/null || echo "${TEMP:-/tmp}")"
STAMP="$TMP_DIR/fabulab-claude-check.stamp"
STRIKES="$TMP_DIR/fabulab-claude-check.strikes"
OUT="$TMP_DIR/fabulab-claude-hook-build/"

changed() { # $1 = dir, rest = find name filters
  local dir="$1"; shift
  [ -d "$dir" ] || return 1
  if [ -f "$STAMP" ]; then
    [ -n "$(find "$dir" -type f \( "$@" \) -newer "$STAMP" -print -quit)" ]
  else
    return 0 # first run: check everything once
  fi
}

errors=""

# Remember the start time: files edited while the checks run must count next time.
NEW_STAMP="$STAMP.new"
touch "$NEW_STAMP"

if changed Assets/scripts -name '*.cs'; then
  result="$(dotnet build Assembly-CSharp.csproj -p:BuildProjectReferences=false -p:OutputPath="$OUT" -v q -nologo 2>&1)"
  # A fresh output folder lacks the referenced assemblies (CS0006): build them once.
  if echo "$result" | grep -q "CS0006"; then
    result="$(dotnet build Assembly-CSharp.csproj -p:OutputPath="$OUT" -v q -nologo 2>&1)"
  fi
  if ! echo "$result" | grep -q "Build succeeded"; then
    errors+=$'C# (dotnet build) failed:\n'"$(echo "$result" | grep -E "error" | sort -u | head -30)"$'\n\n'
  fi
fi

for site in web/client web/admin; do
  if changed "$site/src" -name '*.ts' -o -name '*.tsx'; then
    result="$(cd "$site" && npx tsc -b --noEmit 2>&1)"
    if [ $? -ne 0 ]; then
      errors+="TypeScript ($site, tsc) failed:"$'\n'"$(echo "$result" | head -40)"$'\n\n'
    fi
  fi
done

if [ -z "$errors" ]; then
  mv -f "$NEW_STAMP" "$STAMP"
  rm -f "$STRIKES"
  exit 0
fi

rm -f "$NEW_STAMP"

# Block at most 3 times in a row, so errors Claude cannot fix never trap the session.
strikes=$(( $(cat "$STRIKES" 2>/dev/null || echo 0) + 1 ))
if [ "$strikes" -gt 3 ]; then
  rm -f "$STRIKES"
  echo '{"systemMessage": "El chequeo de compilación sigue fallando después de 3 intentos. Revisá los errores."}'
  exit 0
fi
echo "$strikes" > "$STRIKES"

echo "The compile check failed. Fix these errors before finishing:" >&2
echo "$errors" >&2
exit 2
