#!/bin/bash
# pool.sh FILE: each line = args for r.sh, 4 at a time
cd "$(dirname "$0")"; xargs -P ${J:-3} -L 1 ./r.sh < $1 >> pool.log 2>&1; echo "DONE $1" >> pool.log
