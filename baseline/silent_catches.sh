#!/usr/bin/env zsh
# silent_catches.sh — rule 25 (v3.2.5 H): no catch block in Kmila's code swallows an exception
# without a type/filter and a reason. Lists every offender (file:line and what is missing).
set -u
cd "$(dirname "$0")/../.."
python3 Tests/baseline/silent_catches.py App/Kmila Interpreter Parser LibraryCompiler Debugger SimulatorBench PracticeValidator Tests/Unit
