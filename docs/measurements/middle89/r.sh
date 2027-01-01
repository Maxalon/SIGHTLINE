#!/bin/bash
# r.sh tag bin act heat build base n [ENV=VAL ...]
F=/tmp/claude-0/s/753338524553/scratchpad/middle89
T=$1 B=$2 A=$3 H=$4 P=$5 S=$6 N=$7; shift 7
mkdir $F/out/$T.lock 2>/dev/null || { echo "$T skipped"; exit 0; }
[ $A = 1 ] && A=0
export PATH="$PATH:/usr/lib/dotnet" LIBGL_ALWAYS_SOFTWARE=1 GALLIUM_DRIVER=llvmpipe XDG_CONFIG_HOME=/tmp/claude-0/s/753338524553/scratchpad/middle89/xdg/$T; mkdir -p $XDG_CONFIG_HOME; rm -f $F/out/$T.json
s=$(date +%s)
env SIGHTLINE_BALANCE_POLICY=search SIGHTLINE_BOTACT=$A SIGHTLINE_BOTBUILD=$P SIGHTLINE_BALANCE=$N SIGHTLINE_BALANCE_HEAT=$H SIGHTLINE_BALANCE_BASE=$S SIGHTLINE_BALANCE_JSON=$F/out/$T.json SIGHTLINE_DISCOVERY=1 SIGHTLINE_AITELE=1 SIGHTLINE_KILLTELE=1 "$@" timeout 7000 xvfb-run -a -s "-screen 0 1280x800x24" $F/bin/$B/Sightline > $F/out/$T.log 2>&1; echo "$T exit $? $(( $(date +%s)-s ))s"
