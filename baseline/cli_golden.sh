#!/bin/zsh
# CLI golden check (gate G.6): re-runs `kmila check/sim/synth/flow/fit` over the
# baseline designs and diffs the outputs against a baseline folder.
#
#   Tests/baseline/cli_golden.sh [baseline-cli-dir] [--update]
#
# Default baseline: the newest Tests/baseline/*/cli. --update rewrites the given
# folder instead of diffing (use only to create a NEW dated baseline).
# Requires a Release build of Kmila.CLI (net10.0).
set -u
ROOT=${0:A:h:h:h}
K=$ROOT/App/Kmila/Kmila.CLI/bin/Release/net10.0/kmila
BASE=${1:-$(ls -d $ROOT/Tests/baseline/*/cli | sort | tail -1)}
UPDATE=${2:-}
OUT=$(mktemp -d)
# Kept when an output differs, so it can be inspected (the path is printed).
trap '[[ ${bad:-0} == 0 ]] && rm -rf $OUT' EXIT
[[ -x $K ]] || { echo "missing $K — build Kmila.CLI -c Release first"; exit 2; }

cd $ROOT
for c in 001-and-gate 002-decoder-3to8 003-counter-8bit 128-unsigned-slice-assign 166-case-expr-selector; do
  f=Tests/baseline/cli-designs/$c.vhdl   # single-file designs: entity entry + port stimulus
  $K check $f > $OUT/$c.check.txt 2>&1; echo "check=$?" > $OUT/$c.exit
  $K sim --top-file $f --duration 200ns --output-format vcd -o $OUT/$c.vcd > /dev/null 2>$OUT/$c.sim.err; echo "sim=$?" >> $OUT/$c.exit
  $K synth $f -o $OUT/$c.svg >/dev/null 2>&1; echo "synth=$?" >> $OUT/$c.exit
  $K flow $f -o $OUT/$c.puml >/dev/null 2>&1; echo "flow=$?" >> $OUT/$c.exit
  $K fit $f > $OUT/$c.fit.txt 2>&1; echo "fit=$?" >> $OUT/$c.exit
done
# A design in two files whose top file is not named after an entity (v3.3.2 E): the inferred entry is no unit, so Kmila
# elaborates the top it picks (chain_top) and says so; GHDL 6 gives the same hierarchy and values (baseline README).
m=Tests/baseline/cli-designs/multi-inferred
$K check $m/multi_design.vhdl $m/chain_inv.vhdl > $OUT/multi-inferred.check.txt 2>&1; echo "check=$?" > $OUT/multi-inferred.exit
$K sim -t $m/multi_design.vhdl --file $m/chain_inv.vhdl --duration 50ns -o $OUT/multi-inferred.vcd > /dev/null 2>$OUT/multi-inferred.sim.err; echo "sim=$?" >> $OUT/multi-inferred.exit
# The sim log carries the absolute output path; normalise it so baselines are portable.
sed -i '' -E "s| → .*/([^/]+\.vcd)$| → \1|" $OUT/*.sim.err

if [[ $UPDATE == --update ]]; then
  mkdir -p $BASE && cp $OUT/* $BASE/ && echo "baseline written: $BASE"; exit 0
fi

# Hash a file minus its run-dependent parts (sim timing/path, VCD $date block).
norm() {
  case $1 in
    *.sim.err) sed -E 's/ [0-9]+ms → .*//' $1 ;;
    *.vcd)     sed '/^\$date/,/\$end/d' $1 ;;
    *)         cat $1 ;;
  esac | shasum
}
# The text of a file minus its run-dependent parts (for showing a difference).
norm_text() {
  case $1 in
    *.sim.err) sed -E 's/ [0-9]+ms → .*//' $1 ;;
    *)         cat $1 ;;
  esac
}
cd $OUT
bad=0
for f in *; do
  if [[ ! -f $BASE/$f ]]; then echo "NEW  $f (not in $BASE)"; bad=1; continue; fi
  if [[ "$(norm $BASE/$f)" != "$(norm $f)" ]]; then
    echo "DIFF $f"; bad=1
    # What changed (text outputs; first lines only), baseline first.
    case $f in
      *.svg|*.vcd) echo "     ($(wc -c < $BASE/$f | tr -d ' ') → $(wc -c < $f | tr -d ' ') bytes)" ;;
      *) diff <(norm_text $BASE/$f) <(norm_text $f) | head -8 | sed 's/^/     /' ;;
    esac
  fi
done
[[ $bad == 0 ]] && echo "CLI: all $(ls | wc -l | tr -d ' ') outputs identical to $BASE"
[[ $bad != 0 ]] && echo "CLI: the outputs are kept in $OUT"
exit $bad
