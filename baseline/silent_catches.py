#!/usr/bin/env python3
"""silent_catches.py DIR... — rule 25 check (v3.2.5 H): lists every catch block that swallows an
exception without saying why. A catch whose body does nothing (empty, a comment, or a bare
return/continue/break that does not use the exception) passes only when it is typed or filtered (not `catch {}` /
`catch (Exception)` alone) AND carries the reason in a comment (inside the body or on the line
above the catch). Exit 1 with one line per offender (file:line, the catch, what is missing)."""
import os, re, sys

SKIP_DIRS = {'bin', 'obj', 'node_modules', 'wwwroot', '.git', 'TestResults'}
CATCH = re.compile(r'catch\s*(\([^)]*\))?\s*(when\s*\((?:[^()]|\([^()]*\))*\))?\s*\{')

def offenders(path):
    s = open(path, encoding='utf-8', errors='ignore').read()
    for m in CATCH.finditer(s):
        i = m.end(); depth = 1; j = i
        while j < len(s) and depth:
            depth += {'{': 1, '}': -1}.get(s[j], 0); j += 1
        body = s[i:j - 1]
        code = re.sub(r'//[^\n]*|/\*.*?\*/', '', body, flags=re.S).strip()
        typ, flt = m.group(1), m.group(2)
        if code and not re.fullmatch(r'(return[^;]*;|continue;|break;)', code):
            continue  # the catch does something with the exception
        var = re.search(r'\s(\w+)\s*\)$', typ or '')
        if var and re.search(rf'\b{var.group(1)}\b', code):
            continue  # the exception is turned into an explicit result (return ... ex ...)
        untyped = (typ is None or re.fullmatch(r'\(\s*(System\.)?Exception(\s+\w+)?\s*\)', typ)) and not flt
        line_start = s.rfind('\n', 0, m.start()) + 1
        prev_line = s[s.rfind('\n', 0, max(line_start - 1, 0)) + 1:line_start]
        before_on_line = s[line_start:m.start()]
        reason = bool(re.search(r'//|/\*', body)) or '//' in prev_line or '/*' in prev_line or '//' in before_on_line
        missing = [w for w, bad in (('a type or filter', untyped), ('the reason in a comment', not reason)) if bad]
        if missing:
            line = s.count('\n', 0, m.start()) + 1
            yield f'{path}:{line}: {" ".join(m.group(0).split())[:70]} — missing {" and ".join(missing)}'

found = []
for root in sys.argv[1:]:
    for dp, dn, fn in os.walk(root):
        dn[:] = [d for d in dn if d not in SKIP_DIRS]
        for f in fn:
            if f.endswith(('.cs', '.razor')):
                found.extend(offenders(os.path.join(dp, f)))
print('\n'.join(found))
print(f'[silent-catches] {len(found)} catch block(s) swallow an exception without a type/filter and a reason', file=sys.stderr)
sys.exit(1 if found else 0)
