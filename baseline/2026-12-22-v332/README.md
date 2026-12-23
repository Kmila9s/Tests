# Línea base 2026-12-22 (v3.3.2, VCD por scope y por tipo declarado)

Golden master vigente. Plan: `Documentacion/handoffs/planes/PLAN_2026-12-21_v332_vcd_por_scope_y_costuras.md` (sub-etapas
A, G, E, F, B, C, D y Z; su «Avance» tiene cada gate). `../2026-11-24-v320/` (bench) y `../2026-12-13-v328/` (CLI, strict scan)
quedan como líneas base históricas; `shape.sha256` y `oracle-lut.tsv` siguen en `../2026-12-13-v328/` porque no cambiaron.

## Bench (`bench-kmila-vcd.sha256`)

SHA-256 de `SimulatorBench/Cases/*/results/vhdl/kmila.vcd` sin el bloque `$date`, clave `caso/lenguaje`. La bench simula el
testbench de cada autor tal cual en Kmila y en GHDL 6.0.0 y compara **toda la jerarquía** que vuelca GHDL, por ruta (desde v3.3.2 D;
antes, solo el nivel superior).

Resultado: **149/149** con `SimulatorBench/known-gaps.json` **vacío**; 1318 señales comparadas, 749 de ellas dentro de instancias.

Cambian los **149** hashes respecto de v3.2.0, todos por el formato del VCD de v3.3.2 C, que sigue al de GHDL:
- un `$scope module` por instancia, por iteración de `generate` (`g(0)`) y por bloque, con los scopes vacíos que GHDL escribe;
- en cada scope, los puertos en el orden de la entidad, luego las señales en orden de declaración, luego los scopes hijos;
- el tipo declarado: lógicos, `bit` y `boolean` como `reg 1`, vectores como `reg N` con el rango en el nombre (`cout[7:0]`,
  `s[0:3]`), enteros como `integer 32`, reales como `real 64`;
- `$version` fijo (`Kmila`), sin número de versión, para que el hash no cambie con cada versión.

Los valores no cambian. Verificación: `vcdheader --check` da 0 diferencias de árbol, nombres, tipo, ancho y orden contra la
cabecera de `golden.vcd` en los 271 VCD (149 casos y 122 fixtures); la comparación de valores contra GHDL da 0 diferencias en toda la
jerarquía. Estos hashes son idénticos a los de la base provisional de C (`Kmila-9s-work/bases/v332/bench-C.sha256`), que ya pasó
D, G1, G2 y H6–H8 sin cambios. La corrida por HTTP (`run --http`) da los mismos 149 hashes.

## CLI (`cli/`)

39 salidas de `cli_golden.sh`: las 35 de v3.2.8 más las 4 del caso nuevo `multi-inferred`.

- **Cambian 5 `.vcd`** (`001-and-gate`, `002-decoder-3to8`, `003-counter-8bit`, `128-unsigned-slice-assign`, `166-case-expr-selector`),
  solo por el formato de C (orden de puertos de la entidad, `reg 1` en vez de `wire 1`, rango en el nombre, `$version`); mismos valores.
- Las otras 30 son idénticas a v3.2.8 (los `.sim.err` se copiaron de v3.2.8: solo difieren en los ms, que el script normaliza).
- **Nuevo, `multi-inferred`** (`cli-designs/multi-inferred/`, v3.3.2 E): `kmila sim -t multi_design.vhdl --file chain_inv.vhdl`. El nombre
  del archivo no es una unidad, así que Kmila elabora el top que elige (`chain_top`) y lo avisa (`ENTRY-NOT-FOUND … using "chain_top"`);
  antes corría sin elaborar la instancia y sin decirlo. Verificado contra GHDL 6.0.0 (`ghdl -a chain_inv.vhdl multi_design.vhdl;
  ghdl -r chain_top --vcd --stop-time=50ns`): misma jerarquía (`chain_top`, `u0` con `i`/`o`) y `kmila diff` idéntico.

## Escáner de estrictez (`strict_scan.txt`)

**215 de 1843** archivos con error (v3.2.8: 205 de 1790). `strict_scan.sh` elabora ahora las raíces de cada archivo (v3.3.2 E).
Cada diferencia contra v3.2.8, comparada con GHDL 6.0.0:
- `Fixtures/V327/m2_tb_bad.vhd`, nuevo rechazo: igual que GHDL (`unit "and3" not found`; el fixture es malo a propósito).
- `v319/g104_inout_parcial/part.vhdl`, nuevo rechazo: **GHDL lo acepta**. Es G104b, un límite de Kmila que `sim` ya tenía (asociación
  por partes de un formal `inout`); el usuario decidió catalogarlo y seguir (2026-12-21), en «Pendientes».
- `v327/c8_no_visible/novis.vhdl`, la línea pasa de 31 a 28: la de GHDL (G5).
- Archivos nuevos rechazados, todos como GHDL: `aggr_dyn` y `aggr_var` (`signal name must be static`), `top_e.vhd` (al elaborar:
  `no architecture in library for entity "inv"`), `m15_counter_tb.vhd` (línea 17, `primary expression expected`), `v331/c8_no_visible`.
- `blk_gen.vhdl` (repro y fixture de B) se rechazaba con `GHDL-END-LABEL` por `end block b;` dentro de un `generate`; GHDL lo acepta.
  Era un error de Kmila (no se pasaba la etiqueta del bloque): corregido en Z, con la prueba `CheckServiceTests`; ahora se acepta.
- El resto son archivos nuevos (repros y fixtures de v3.3.1 y v3.3.2) que se aceptan.
