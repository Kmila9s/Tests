# M18 — `use work.x` of a unit no file declares

`uses_missing.vhd` is the UI's repro verbatim (`Documentation` ui2-b `handoffs/repros_ui/M18_use_work_sin_paquete/`); the others
are written for M18. What GHDL 6.0.0 says (`ghdl -a --std=08 <files>`, 2026-12-25):

| Files | GHDL 6.0.0 |
|---|---|
| `uses_missing.vhd` | `uses_missing.vhd:3:10:error: unit "missing_pkg" not found in library "work"` |
| `my_pkg.vhd uses_my_pkg.vhd` | no error |
| `my_pkg.vhd uses_misspelled.vhd` | `uses_misspelled.vhd:3:10:error: unit "my_pkgg" not found in library "work"` |
| `uses_work_all.vhd` | no error |

The board's case uses `../kmila_hw/uart_probe.vhd` (line 6 `use work.kmila_hw.all`): alone, GHDL gives
`uart_probe.vhd:6:10:error: unit "kmila_hw" not found in library "work"`; after `kmila_hw.vhd kmila_hw_models.vhd`, no error.
