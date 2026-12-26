#!/usr/bin/env bash
# Random clicks and keys through the real input handlers (src/Monkey.cs). By hand from a session, not a gate, not CI.
#   bash scripts/monkey.sh <outdir> <first seed> <last seed> [sessions a profile, default 5] [NAME=value ...]
# Every seed is one new profile and a chain of launches on it, so what is saved has to load again. Build Release first.
#   bash scripts/monkey.sh /tmp/monkey 1 20 5 SIGHTLINE_ACT=2 SIGHTLINE_MONKEY_FROM=9 SIGHTLINE_MONKEY_TOUGH=1
# Again, the very same: bash scripts/monkey.sh <outdir> --replay <seed>.<session>       (add SIGHTLINE_MONKEY_LOG=<file> for every input)
# SIGHTLINE_MISSION=<n> (with OBJ, TOWER, BIGMAP, STAGE) starts that mission by hand instead; nothing is saved then.
set -u
cd "$(dirname "$0")/.."
out="${1:?outdir}"; mkdir -p "$out"; out="$(cd "$out" && pwd)"
export LIBGL_ALWAYS_SOFTWARE=1 GALLIUM_DRIVER=llvmpipe
bin="${MONKEY_BIN:-bin/Release/net8.0/Sightline}"      # a copy elsewhere, to go on building meanwhile
if grep -rnE 'Raylib\.(IsKey|IsMouseB|GetMouse|GetKeyP|GetChar|GetTime|GetFrameTime)[A-Za-z]*\(' src --include=*.cs | grep -v '^src/Input.cs' | grep -vE ':[0-9]+: *//|// .*Raylib\.'; then
  echo "MONKEY: the lines above ask raylib instead of Inp (src/Input.cs), so the monkey cannot reach them"; exit 2; fi
play() {   # play <name> <seed>: one launch
  env "${more[@]}" XDG_CONFIG_HOME="$out/monkey-$run" SIGHTLINE_MONKEY="$2" timeout 900 xvfb-run -a -s "-screen 0 1280x800x24" "$bin" 2>"$out/$1.err" | grep -vE '^(INFO|WARNING):|^    >' > "$out/$1.txt"
  local rc=${PIPESTATUS[0]}; [ "$rc" = 0 ] || echo "$1: exit code $rc" | tee -a "$out/$1.txt"
}
if [ "$2" = --replay ]; then
  name="$3"; shift 3; run=replay; rm -rf "$out/monkey-$run"; mkdir -p "$out/monkey-$run"; tar -C "$out/monkey-$run" -xf "$out/$name.before.tar"
  mapfile -t more < "$out/$name.env"; more+=("$@"); play "$name.replay" "$(sed -n 's/^SEED=//p' "$out/$name.env")"; cat "$out/$name.replay.txt"; exit
fi
first="$2" last="$3" chain="${4:-5}"; shift; shift; shift; [ $# -gt 0 ] && shift; more=("A=1" "$@")
for ((s = first; s <= last; s++)); do
  run="$s"; rm -rf "$out/monkey-$run"; mkdir -p "$out/monkey-$run"
  for ((k = 1; k <= chain; k++)); do
    seed=$((s * 100 + k)); printf '%s\n' "SEED=$seed" "${more[@]}" > "$out/$s.$k.env"; tar -C "$out/monkey-$run" -cf "$out/$s.$k.before.tar" .
    play "$s.$k" "$seed"; grep -HE '^MONKEY (FIND|CRASH)' "$out/$s.$k.txt"
  done
done
# what the whole set reached
cat "$out"/[0-9]*.txt | grep -oE '^MONKEY: .*' | sed -E 's/.*game=([0-9.]+)min.*inputs (.*)/\1 \2/' | awk '{m+=$1; for(i=2;i<=NF;i++){split($i,a,"="); n[a[1]]+=a[2]; t+=a[2]}} END{printf "TOTAL %d launches, %.1f hours of play, %d inputs:", NR, m/60, t; for(k in n) printf " %s=%d", k, n[k]; print ""}'
cat "$out"/[0-9]*.txt | grep '^  SEEN' | awk '{n=$2; $1=$2=""; s[$0]+=n} END{for(k in s) print s[k] k}' | sort -k2 > "$out/seen.txt"
echo "what was reached: $out/seen.txt"
