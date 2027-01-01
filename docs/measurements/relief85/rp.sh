#!/bin/bash
# rp.sh dose dir heat policy missions reps [bin]
S=/tmp/claude-0/s/753338524553/scratchpad/relief85; T=$2_$4_$1
export LIBGL_ALWAYS_SOFTWARE=1 GALLIUM_DRIVER=llvmpipe XDG_CONFIG_HOME=$S/xdg/rp_$T SIGHTLINE_BALANCE_JSON=$S/xdg/rp_$T/b.json; mkdir -p $XDG_CONFIG_HOME
SIGHTLINE_DOSE=$1 SIGHTLINE_REPLAY=$S/$2:$5:$6 SIGHTLINE_BALANCE=300 SIGHTLINE_BALANCE_HEAT=$3 SIGHTLINE_BALANCE_BASE=1250000 SIGHTLINE_BALANCE_POLICY=$4 timeout 3000 xvfb-run -a -s "-screen 0 1280x800x24" $S/bin/${7:-x}/Sightline > $S/rp/$T.log 2>&1; echo "rp $T $? $(grep -c '^REPLAY' $S/rp/$T.log)" >> $S/pool.log
