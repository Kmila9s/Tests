#!/bin/zsh
# UI2-C · the functional and integration suite, the UI's gate (not in run-all.sh nor in the CI).
# It needs Kmila.Web built in Release (cd App/Kmila && dotnet build Kmila.Web -c Release -f net10.0) and
# brings up its own fresh instance on :5301 (KMILA_FUNC_PORT) with an empty HOME; never the :5299 one.
#   zsh run-func.sh                      # every test
#   zsh run-func.sh tests/20-func/c1-inicio   # a folder or file (any Playwright argument)
# Two parts can run at once, each with its own port, instance and results:
#   KMILA_FUNC_PORT=5302 zsh run-func.sh tests/20-func/c08-practica &
# KEEP_FUNC_HOME=1 keeps the instance's HOME (data and log) even when the run passes; a failed run
# always keeps it. KMILA_PW_CHROMIUM picks another Chromium build (as pw.sh does).
# The server's log is part of the gate: a warn/fail/crit entry that helpers/serverLogBudget.mjs does not
# expect (with its reason) fails the run, even when every test passed.
set -u
cd "${0:A:h}"
: ${KMILA_PW_CHROMIUM:=$HOME/Library/Caches/ms-playwright/chromium_headless_shell-1228/chrome-headless-shell-mac-arm64/chrome-headless-shell}
[[ -x $KMILA_PW_CHROMIUM ]] && export KMILA_PW_CHROMIUM || unset KMILA_PW_CHROMIUM
port=${KMILA_FUNC_PORT:-5301}
[[ $port == 5301 ]] && export KMILA_FUNC_SUFFIX= || export KMILA_FUNC_SUFFIX=-$port # as FUNC_SUFFIX in fixtures/funcServer.ts
state=./.func-state$KMILA_FUNC_SUFFIX.json
start=$(date +%s)
./node_modules/.bin/playwright test -c playwright.func.config.ts "$@"
code=$?
secs=$(( $(date +%s) - start ))
home=$(node -e 'try{console.log(require(process.argv[1]).home)}catch{}' $state)
log=$(node -e 'try{console.log(require(process.argv[1]).log)}catch{}' $state)
echo "[func] playwright exit $code in ${secs}s"
if [[ -n $log ]]; then
  node helpers/serverLogBudget.mjs "$log" || { [[ $code -eq 0 ]] && code=1; }
else
  echo "[func] no instance log to check (did the globalSetup run?)"; [[ $code -eq 0 ]] && code=1
fi
echo "[func] exit $code"
node helpers/testidCoverage.mjs || echo "[func] the test-id coverage report failed (see above)"
if [[ $code -eq 0 && -z ${KEEP_FUNC_HOME:-} && -n $home && $home == ${TMPDIR:-/tmp}* ]]; then
  rm -rf -- "$home" && echo "[func] removed HOME $home"
elif [[ -n $home ]]; then
  echo "[func] HOME kept at $home (log: $home/kmila-web.log)"
fi
exit $code
