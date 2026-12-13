#!/bin/zsh
# Runs locally exactly what CI runs for the multi-HDL suites (Fase 0, v3.0.12),
# from a checkout where the repos are siblings (Kmila-9s/{Parser,…,App/Kmila,
# Tests,SimulatorBench,PracticeValidator}). Needs GHDL 6 and Node (18+) on the PATH.
#   zsh Tests/run-all.sh        (from the Kmila-9s root or anywhere inside it)
# Exits non-zero at the first failing step.
set -e
ROOT=${0:A:h:h}
step() { print -P "\n%B== $1%b"; }

step "silent catches: no catch swallows an exception without a type/filter and a reason (rule 25)"
zsh $ROOT/Tests/baseline/silent_catches.sh

step "ui guards: fixed sizes (rule 29) and token contrast"
node $ROOT/Tests/ui/fixed_sizes.mjs
node $ROOT/Tests/ui/contrast.mjs

step "unit tests (Kmila.Engine.Tests: front-end, parser, Interpreter suites)"
dotnet test $ROOT/Tests/Unit/Kmila.Engine.Tests -c Release -f net10.0 -p:TargetFrameworks=net10.0
step "Interpreter smoke (the Interpreter CI job: corpus parse + synthesis, IEEE/GHDL rejections reported)"
(setopt pipefail; cd $ROOT/Interpreter && dotnet run -c Release -f net10.0 -p:TargetFrameworks=net10.0 | grep -E "\[FAIL\]|\[OK\]|Test Results")
step "unit tests (Kmila.Shared.Tests: engine, TestKit, fixture cases, content)"
dotnet test $ROOT/Tests/Unit/Kmila.Shared.Tests -c Release -f net10.0 -p:TargetFrameworks=net10.0

cd $ROOT/SimulatorBench
dotnet build -c Release -p:TargetFrameworks=net10.0
step "bench: golden master (authors' testbenches verbatim, ratcheted by known-gaps.json) + hashes"
dotnet run -c Release --no-build -- run
BASELINE=$(ls -d $ROOT/Tests/baseline/*/bench-kmila-vcd.sha256 | sort | tail -1)
dotnet run -c Release --no-build -- hash --check "$BASELINE"

step "concurrency: bench and fixture cases all at once give the histories they give one by one (v3.2.7 C7d)"
TRACES=$(mktemp -d)
for cases in Cases ../Tests/Unit/Kmila.Shared.Tests/Fixtures/Cases; do
  serial=$TRACES/${${cases//\//_}//./}.sha256   # one file per corpus: a baseline is never overwritten
  dotnet run -c Release --no-build -- trace --cases $cases --write $serial
  dotnet run -c Release --no-build -- trace --cases $cases --parallel 0 --check $serial
done
rm -r -- "${TRACES:?}"

step "shape: synthesis, resources and flow of every design, against the newest shape baseline"
SHAPE=$(ls $ROOT/Tests/baseline/*/shape.sha256 | sort | tail -1)
dotnet run -c Release --no-build -- shape --skip shape-skip.tsv --check "$SHAPE"

step "lutcheck: the LUT estimate against the yosys column of the newest LUT baseline (ratchet; yosys itself runs only in CI)"
LUTS=$(ls $ROOT/Tests/baseline/*/oracle-lut.tsv | sort | tail -1)
dotnet run -c Release --no-build -- lutcheck --from "$LUTS" --ratchet "$LUTS"

step "ffcheck: register bits of the synthesis fixtures equal ghdl synth's"
dotnet run -c Release --no-build -- ffcheck --fixtures --strict

step "practices: solutions, GHDL oracle (ratchet), starters"
cd $ROOT/PracticeValidator
dotnet run -c Release -p:TargetFrameworks=net10.0

step "all green"
