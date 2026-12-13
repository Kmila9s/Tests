# lut-retained — casos retenidos para el residuo de LUT

**Fecha:** 2026-12-06

## Propósito

Casos **retenidos** para medir el residuo del estimado de LUT de Kmila en v3.2.7 (etapa L), comparado contra yosys `synth_ice40`. Se **congelan antes de escribir las reglas** del estimador: ninguna regla se ajusta mirando estos diseños, y los diseños no se cambian para que una regla acierte.

Cada categoría tiene 3 diseños estilo libro de texto que ejercen la primitiva y 1 contraejemplo (`counter-*.vhd`): un diseño parecido donde la regla de la categoría **no** debe aplicar. Su primera línea explica qué ejerce o, en el contraejemplo, por qué la regla no aplica.

## Origen y licencia

Todos los diseños son de **elaboración propia**, del mismo autor del proyecto Kmila-9s, y se publican bajo licencia **MIT**. No se copiaron de libros ni de repositorios de terceros. Siguen el estilo de un libro de diseño digital: VHDL-2008 sintetizable que solo usa `ieee.std_logic_1164` e `ieee.numeric_std`.

## Verificación

Cada diseño pasó, con **GHDL 6.0.0**, `ghdl -a --std=08` y `ghdl synth --std=08 <archivos> -e <top>` **sin latches** (sin `--latches`) y sin errores: **52/52**. GHDL solo emitió notas informativas `found RAM` en las memorias de `async-read-memory` y `register-memories`. Cada nombre de entidad es único en toda la carpeta.

## Categorías y archivos

### integer-widths
- `clock-mmss.vhd` (`iw_clock_mmss`): reloj mm:ss con contadores `integer range 0 to 9` y `0 to 5` y comparaciones de fin de cuenta.
- `level-meter.vhd` (`iw_level_meter`): puertos `natural range 0 to 1023` e `integer range 0 to 3`; comparaciones y restas acotadas.
- `saturating-accumulator.vhd` (`iw_sat_accum`): acumulador con saturación, con entrada `-128 to 127` y registro `-2048 to 2047`.
- `counter-free-integer.vhd` (`iw_free_integer`): contraejemplo; `integer` sin rango (32 bits), no hay rango que permita estrechar el ancho.

### variable-loops
- `popcount16.vhd` (`vl_popcount16`): `for` con una variable acumuladora; cuenta los unos de 16 bits (registrado).
- `leading-zeros.vhd` (`vl_leading_zeros`): `for` con variables entera y booleana; cuenta los ceros a la izquierda.
- `checksum-parity.vhd` (`vl_checksum`): dos `for` sobre variables, la suma de 4 bytes y la paridad de 32 bits.
- `counter-bit-reverse.vhd` (`vl_bit_reverse`): contraejemplo; el `for` solo invierte el orden de los bits (cableado, sin lógica).

### async-read-memory
- `regfile-8x8.vhd` (`arm_regfile8x8`): 8x8 con escritura síncrona y lectura asíncrona concurrente.
- `coef-table-16x4.vhd` (`arm_coef_table`): tabla de 16x4 con valores iniciales; escritura y lectura asíncrona por la misma dirección.
- `dual-read-4x16.vhd` (`arm_dual_read4x16`): 4x16 con dos puertos de lectura asíncronos.
- `counter-sync-read-16x8.vhd` (`arm_sync_read16x8`): contraejemplo; la lectura es síncrona (candidata a RAM de bloque).

### controller-counters
- `clock-divider.vhd` (`cc_clock_divider`): divisor de reloj con un contador `0 to DIV-1` (generic), un pulso de habilitación y una salida que conmuta.
- `load-timer.vhd` (`cc_load_timer`): temporizador descendente de 12 bits con carga, habilitación, ocupado y fin.
- `debounce.vhd` (`cc_debounce`): antirrebote con sincronizador, contador de estabilidad y pulso al presionar.
- `counter-free-running.vhd` (`cc_free_running`): contraejemplo; un contador libre de 8 bits sin carga ni comparación, que es solo un incrementador.

### fsm-onehot
- `traffic-light.vhd` (`fo_traffic_light`): FSM Moore de 6 estados enumerados con temporizador.
- `sequence-detector.vhd` (`fo_seq_detect`): FSM Mealy de 5 estados que detecta 10110 con traslape (dos procesos).
- `vending-machine.vhd` (`fo_vending`): FSM Moore de 7 estados de una máquina expendedora.
- `counter-state-port.vhd` (`fo_state_port`): contraejemplo; el registro de estado es el puerto de salida (constantes, no un enumerado), así que yosys no lo extrae ni lo recodifica.

### priority
- `priority-encoder8.vhd` (`pr_encoder8`): codificador de prioridad 8 a 3 con `if/elsif` y una señal de válido.
- `fixed-arbiter4.vhd` (`pr_arbiter4`): árbitro de prioridad fija de 4 entradas con concesión registrada que se retiene.
- `interrupt-controller.vhd` (`pr_irq_ctrl`): 8 interrupciones con pendientes, máscara, flanco y vector por cadena `if/elsif`.
- `counter-case-mux4.vhd` (`pr_case_mux4`): contraejemplo; `case` con ramas mutuamente excluyentes, sin cadena de prioridad.

### decoders
- `decoder-3to8.vhd` (`dc_dec3to8`): decodificador 3 a 8 con habilitación (`case` + `when others`).
- `hex-to-7seg.vhd` (`dc_hex7seg`): de hexadecimal a 7 segmentos con blanking.
- `opcode-decoder.vhd` (`dc_opcode_ctrl`): de opcode de 4 bits a señales de control de una CPU didáctica.
- `counter-case-select.vhd` (`dc_case_select`): contraejemplo; un `case` que elige entre buses de datos (mux), no constantes.

### variable-shift
- `barrel-shifter8.vhd` (`vs_barrel8`): barrel shifter de 8 bits (shift y rotate a ambos lados) con una cantidad de 3 bits.
- `shift-left16.vhd` (`vs_shl16`): `shift_left(x, to_integer(n))` de 16 bits, registrado.
- `arith-shift32.vhd` (`vs_sra32`): desplazamiento aritmético o lógico a la derecha de 32 bits con una cantidad de 5 bits.
- `counter-const-shift.vhd` (`vs_const_shift`): contraejemplo; desplazamientos constantes (cableado más un mux 2:1).

### carry
- `add-sub16.vhd` (`ca_addsub16`): sumador/restador de 16 bits con acarreo y desbordamiento.
- `magnitude-compare24.vhd` (`ca_compare24`): comparador de 24 bits con y sin signo (lt/eq/gt).
- `pc-unit.vhd` (`ca_pc_unit`): PC de 20 bits con incremento de +4 y un sumador de desplazamiento con signo.
- `counter-equality16.vhd` (`ca_equality16`): contraejemplo; la igualdad de 16 bits se hace con XOR y reducción, sin acarreo.

### sum-of-products
- `boolean-functions.vhd` (`sp_bool_funcs`): mayoría de 3 y de 5, `f1 = Σm(1,3,4,7,9,11,12,14)` y una alarma.
- `mux8-with-select.vhd` (`sp_mux8`): mux 8:1 de 4 bits con `with ... select`.
- `truth-table4.vhd` (`sp_truth_table`): `case` sobre la concatenación de entradas; primos, BCD válido y exceso-3.
- `counter-parity16.vhd` (`sp_parity16`): contraejemplo; la paridad XOR de 16 bits no tiene una suma de productos compacta.

### multipliers-no-dsp
- `mult4x4.vhd` (`mu_mult4x4`): multiplicador sin signo 4x4 con entradas y salida registradas.
- `mac6x6.vhd` (`mu_mac6x6`): MAC con signo 6x6 y un acumulador de 16 bits.
- `mult-by-constant.vhd` (`mu_mult_const`): `x*10`, `x*7` y un multiplicador 8x4 sin signo.
- `counter-power-of-two.vhd` (`mu_power_of_two`): contraejemplo; `x*8` y `x*16` se reducen a desplazamientos.

### register-memories
- `regfile-2r1w.vhd` (`rm_regfile_2r1w`): 8x16 con 1 escritura, 2 lecturas síncronas y r0 fijo en cero.
- `fifo8x8.vhd` (`rm_fifo8x8`): FIFO de 8x8 en registros con full/empty y lectura síncrona.
- `stack8x8.vhd` (`rm_stack8x8`): pila LIFO de 8x8 en registros con push/pop y error.
- `counter-ram256x8.vhd` (`rm_ram256x8`): contraejemplo; RAM de 256x8 de un puerto con lectura síncrona, que cabe en una RAM de bloque.

### hierarchy
En los diseños de varios archivos, el archivo del top lleva el nombre de su entidad (así `lutcheck` sabe cuál es el top).

- `ripple-adder8/` (top `hi_ripple_adder8`; sub `hi_full_adder`): 8 sumadores completos con `for generate` y `entity work.`.
- `bcd-counter4/` (top `hi_bcd_counter4`; sub `hi_bcd_digit`): 4 dígitos BCD encadenados con `for generate` y componente.
- `accumulator-datapath/` (top `hi_acc_datapath`; subs `hi_reg8`, `hi_alu8`): dos registros y una ALU instanciados como componentes.
- `counter-two-architectures.vhd` (top `hi_arch_select`; sub `hi_bit_unit`): contraejemplo; una entidad con dos arquitecturas (`popcount` y `parity`) donde el top instancia `entity work.hi_bit_unit(parity)`; solo cuenta la arquitectura elegida.

## Estimado de Kmila al congelar

`kmila-before.tsv` guarda el estimado de LUT de Kmila de cada entidad al congelar los diseños (2026-12-06, motor v3.2.7 hasta C4a, antes de cualquier regla de L), tal como lo da `lutcheck`. La columna de yosys `synth_ice40` sale del job `lutcheck` del CI (rama temporal `oracle-v327`) y se agrega en `yosys-before.tsv` sin tocar los diseños.

## yosys al congelar

`yosys-before.tsv` (clave, yosys `synth_ice40`, Kmila) y `yosys-before-detail.tsv` (celdas por tipo) son las filas de los retenidos del job `lutcheck` del pipeline 1569 de la rama temporal `oracle-v327` (2026-12-07), sin tocar los diseños. 45 de las 53 entidades tienen cuenta de yosys. Las 8 memorias (`async-read-memory/*`, `register-memories/*`) dan `n/a:yosys`: yosys no analiza el Verilog que GHDL escribe para su RAM (`syntax error, unexpected TOK_ID`). El problema está en el camino del oráculo, no en los diseños: GHDL los sintetiza sin error.
