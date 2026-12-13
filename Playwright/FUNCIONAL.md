# Suite funcional y de integración (UI2-C)

Gate de UI de Kmila.Web. Plan: `Documentacion/handoffs/planes/PLAN_2026-12-11_ui2c_b4b_y_suite_funcional.md`.

```sh
cd App/Kmila && dotnet build Kmila.Web -c Release -f net10.0   # la suite usa --no-build
cd Tests/Playwright && zsh run-func.sh                         # todo
zsh run-func.sh tests/20-func/c02-proyectos                    # una pantalla
KEEP_FUNC_HOME=1 zsh run-func.sh                               # conservar datos y log aunque pase
```

- **Instancia propia por corrida:** Kmila.Web en `:5301` (`KMILA_FUNC_PORT`) con un HOME vacío en `$TMPDIR/kmila-pw-func-*`. Sus datos van a `<HOME>/KmilaData` por `KMILA_DATA_DIR` (P13, regla 36): la suite falla si aparece una base en `<HOME>/Library/Application Support/KmilaData`. Nunca usa la instancia de `:5299` ni sus datos, ni la base real del usuario.
- **Al terminar** solo detiene ese puerto. Borra el HOME si la corrida pasó; si falló, lo conserva con `kmila-web.log`.
- **No entra a `run-all.sh` ni al CI** (decisión del usuario del 2026-12-11).
- **Presupuesto de errores** (`fixtures/func.ts`): un error de página, un `console.error`, una petición fallida o una respuesta 5xx hacen fallar la prueba. Las excepciones están listadas con su motivo.
- **Presupuesto del log del servidor** (`helpers/serverLogBudget.mjs`, lo corre `run-func.sh`): una entrada `warn:`, `fail:` o `crit:` del `kmila-web.log` de la instancia hace fallar la corrida aunque pasen todas las pruebas. Se lista con su línea, su categoría y su mensaje. Solo se aceptan las de su lista `EXPECTED`, cada una con su motivo: la redirección HTTPS (la instancia es solo HTTP), la primera clave de DataProtection en un HOME vacío y el acomodo roto que provoca a propósito `c06-mesa`. El reporte va a `test-results/func/server-log-budget.txt`.
- **Proyectos de Playwright:**
  - `func-escritorio` (1440×900) corre todo salvo `@movil`;
  - `func-movil` (390×844, táctil) corre solo `@movil`.
- **Medidor de testids:** `helpers/testidCoverage.mjs` lo corre al final y deja la lista en `test-results/func/testid-coverage.txt`. Al cerrar UI2-C (2026-12-13): 264 de 414 (63,8 %).

## Matriz de cobertura

| Pantalla | Archivo | Qué cubre |
|---|---|---|
| C1 · Primer uso, rail, Inicio | `c01-inicio/inicio.spec.ts` | primer uso y sus 3 acciones; el rail navega y marca el lugar actual (también en `/logs` y `/concepts`); menú de cuenta: tema, idioma y acerca de; Simple: «Continuar» y recientes; Avanzado: lanzador con teclado y vista previa |
| C2 · Proyectos | `c02-proyectos/proyectos.spec.ts` | galería de plantillas (y la opción de biblioteca); galería de ejemplos: buscar, sin resultados y abrir; buscar por nombre y descripción; orden por el último abierto; ⋯ Detalles con validación del nombre; ⋯ Exportar → importar como proyecto y como ejemplo (borrar el ejemplo); un archivo roto da su motivo; ⋯ Eliminar con confirmación |
| C3 · Editor | `c03-editor/editor.spec.ts` | ⌘S y persistencia tras recargar; cerrar una pestaña sucia (cancelar o descartar); ⌘T divide (sin errores de consola); vista previa de Markdown; mover un archivo a una carpeta; ⌘B, F5; un error de sintaxis con archivo y línea en Problemas, subrayado en Monaco, y clic que lleva a la línea; expresión incompleta con su error en la línea 11 (M5/P10); ⌘B con errores en Problemas termina como fallo (M6/P11) |
| C4 · Compilar y simular | `c04-simular/simular.spec.ts` | ajustes de simulación: FPGA, duración y unidad, reloj propio y restablecer; Salida: exportar `.log` y limpiar; una corrida larga se pausa y reanuda desde la línea de tiempo y el rail, y se detiene desde el rail; corridas guardadas: fijar, renombrar, exportar, importar, comparar y borrar (en su fila); Simple: la ficha de problemas lleva a la línea; un ejemplo abre en modo testbench con su testbench y lo corre |
| C5 · Ondas, circuito y diseño | `c05-ondas/ondas.spec.ts` | visor: acercar, alejar y restablecer; mostrar u ocultar el reloj; ocultar una señal y restaurarla con su ficha; abrir un bus en sus bits; modo valor y traza; base global (sus seis bases) y por señal; estilo Kmila y Clásico; exportar SVG, PNG ×2, un rango (y el aviso de un rango después de la corrida) y VCD; punto de ruptura de tiempo que pausa la corrida siguiente; esquemático: cada modo, cambio de estilo, una nota que se guarda y se borra, exportar; flujo: SVG, PNG y UML; árbol del diseño: la entidad, «Aplanado», elegir una señal (también en las ondas); los recursos cambian con la FPGA |
| C6 · Mesa de trabajo | `c06-mesa/mesa.spec.ts` | (Avanzado) un panel flota, se mueve por su cabecera, se redimensiona por su esquina y se acopla; una sección sale por su asa (clic o Enter), se arrastra a la derecha y vuelve a casa; una pestaña arrastrada a otra pila se une, soltada al centro flota; menú del panel: dividir, mover de zona y ocultar en esta vista; presets (fábrica, escribir, depurar, enfoque, visual) con los tamaños de cada zona y «Descartar»; «Guardar acomodo» para todos sobrevive a recargar y otro proyecto lo usa; plegar la línea de tiempo persiste y una pestaña la despliega; un acomodo guardado roto se avisa con su motivo (línea y posición) y se usa el de fábrica |
| C6 · Visual | `c06-visual/visual.spec.ts` | paleta: buscar, sin resultados (nombra lo buscado), agregar por clic, Enter o arrastre al lienzo; cablear cada pin, guardado automático (pendiente/guardando → guardado) a `main.kviz`, sobrevive a recargar; Backspace en la lista de un pin no borra el widget (arreglo de UI2-C6); deshacer y rehacer con ⌘Z/⌘⇧Z y con sus botones; en `/visual/{id}`: correr, el interruptor enciende el LED, velocidad marcada en ⋯ y su regulación en ms, detener y «Volver»; pausa en un tick (un tick inválido se rechaza nombrando lo escrito), la corrida no se mueve y «Reproducir» sigue; el tick de la pausa en el transporte (`test.fail`, M8); exportar PNG, SVG y PDF con su firma y el nombre `kmila-canvas-<proyecto>-<sello>`; Simple: el tablero de un ejemplo corre con F5 en el editor, un interruptor enciende su LED, el rail pausa y reanuda, «Simular» lo detiene |
| C7 · Aprender | `c07-aprender/aprender.spec.ts` | mapa por pasos (un módulo va después de lo que requiere) y vista por asignatura con las mismas tarjetas; buscar una lección, sin resultados (repite lo buscado) y limpiar; lección: anterior y siguiente, modo lectura (`data-reading`), marcar hecha (la cuenta el medidor de /learn) y desmarcar, índice con su búsqueda, «continuar» a la última abierta; «Pruébalo»: corre la muestra con su onda, un cambio que no carga dice qué y dónde (línea 11), «Restaurar» y «Abrir en el editor»; concepto: el reproductor avanza y reinicia, una respuesta incorrecta explica y deja reintentar, la correcta marca el concepto (lo cuenta el medidor); ejercicio de bloques: un programa incorrecto da la pista 1/3 y su repetición, el correcto 3 estrellas y hecho, y las mejores estrellas siguen tras recargar |
| C8 · Práctica | `c08-practica/practica.spec.ts` | catálogo: filtros por dificultad y por modalidad («Todos» los devuelve), buscar, sin resultados y limpiar; un ejercicio de cada modalidad (desde cero, corregir, completar): el código inicial tal cual no queda resuelto (compilación fallida o respuesta incorrecta con instante, señal y obtenido ≠ esperado) y la solución de referencia (la de PracticeValidator) sí, con cada prueba en verde y todas reveladas; pistas: bloqueadas sin intentos, ganadas con dos intentos fallidos distintos, forzadas con «Me atoré», y la nota de uso; historial: cargar un intento; una forma que GHDL rechaza da un aviso y se califica por comportamiento (regla 26); exportar la sesión en Markdown y ZIP; restablecer; el progreso (medidor y tarjetas resueltas) sigue tras recargar |
| C9 · Ajustes, Registros, Fuentes y Privacidad | `c09-ajustes/ajustes.spec.ts` | tema, tamaño de texto, estilo de onda y modo lectura se aplican al momento y siguen tras recargar; sincronización Código/Bloques, repetición en vivo, valores iniciales, búfer del Visual y modo de compilación de bibliotecas se guardan; limpiar la caché dice cuántos archivos borró; FPGA propia: plantilla, importar (aparece en el selector), un archivo roto se nombra y dice dónde se rompe, borrar; idioma propio: plantilla, importar con su nombre, exportar el diccionario actual, borrar; biblioteca propia: importar (lista sus paquetes), ver su código (Esc cierra), borrar; reiniciar el progreso pide confirmación; exportar un proyecto como paquete `.kmila`; Acerca de (versión, enlaces externos, Fuentes); Registros: nivel, buscar, pausa, seguir, exportar y limpiar; Fuentes: «Recomendadas» y «Todas»; Privacidad abre |
| C10 · Integración | `c10-integracion/integracion.spec.ts` | I1: cinco diseños (medio sumador con su testbench, el mismo en modo testbench, contador con reloj, `ps_steps` con instantes sub-ns y el ejemplo del semáforo) se escriben en Monaco, se corren en la App y el VCD del visor se compara cambio por cambio, al femtosegundo, contra `kmila sim --output-format vcd` (Kmila.CLI Release, `helpers/engineVcd.ts`); cada diferencia nombra señal, instante y los dos valores, y una comparación sin cambios no pasa; I2 lo cubre C8 (la solución de referencia de PracticeValidator resuelve y el código inicial no, por modalidad); I3: un proyecto sale como paquete `.kmila` y vuelve con los mismos archivos byte por byte; I4: proyectos, archivos, progreso de lecciones y ajustes siguen tras reiniciar el servidor sobre el mismo HOME; I5: cada ejemplo del catálogo abre, compila y corre sin errores y su onda tiene señales |
| C11 · Teléfono y cierre | `c11-movil/movil.spec.ts` (proyecto `func-movil`, 390×844 táctil, etiqueta `@movil`); `c03-editor` y `c04-simular` (arreglos de C11) | en el teléfono: Inicio, crear un proyecto, escribir y guardar el diseño en su `main.vhd`, simular y leer las ondas; el catálogo de Práctica, enviar la solución de referencia de la compuerta XOR («resuelto») y abrir el historial; el mapa de Aprender, una lección y la siguiente; en cada paso `layoutProblems()` sin problemas (nada se desborda, nada tapado o recortado, controles de 44×44); un aviso que tapa un control no cuenta (es pasajero; su «×» sí se mide). Escritorio: lo guardado en el `main.vhd` del proyecto es lo que corre y una corrida no lo revierte en disco ni tras recargar (c03, Simple); una edición tras correr es lo que simula la siguiente corrida (c04) |

## Pruebas marcadas `test.fail()` (fallas del motor en su cola)

| Prueba | Entrada | Qué espera |
|---|---|---|
| `c06-visual` «paused at a tick, the transport shows that tick» | M8 | pausado en el tick 50, el transporte dice «tick 50» (hoy «tick 49»: `VisualRunCoordinator` pausa antes de correr el tick) |
| `c10-integracion` «I1 · a testbench in its own file, run as the active file» | M9 | correr el testbench como archivo activo da las ondas del motor (hoy la instancia del diseño no se elabora y `s` queda en su valor inicial; GHDL da `s=1` en 0) |

Cuando la entrada quede hecha, la prueba empieza a «pasar inesperadamente» y la UI le quita el `test.fail()`.

Lo que la suite no cubre, con su motivo:

- **Inicio de sesión real de GitHub y control de versiones remoto:** no hay un IdP de prueba.
- **Lo que abre ventanas externas** (encuesta, enlaces): solo se verifica la URL que se pide.

## Specs viejos, archivados (decisión 3 del 2026-12-11; archivados por decisión del usuario el 2026-12-13)

Están fuera del conjunto acordado porque quedaron obsoletos con UI1 y UI2. Desde el 2026-12-13 viven en `archivo/`, con la misma ruta relativa que tenían en `tests/`: siguen en git, sin editarse, pero fuera de `testDir`, así que ninguna corrida los toma. Esta tabla dice qué prueba de la suite cubre hoy lo que verificaban.

| Spec viejo | Qué verificaba | Lo cubre ahora |
|---|---|---|
| `01-chrome/burger-visibility.spec.ts` | menú hamburguesa de la barra superior antigua por ancho | la barra se retiró con UI1; el rail y los cajones por ancho: `c01-inicio` y `@movil` (C11) |
| `10-tooltips/kmila-tooltip.spec.ts` | tooltips de la barra antigua | C9/C11 (tooltips de los controles que sí existen) |
| `11-visual/*` | lienzo Visual de la versión 1 (cables, guardar, dispositivos) | C6 (Visual) |
| `99-audit/*` | auditorías y capturas puntuales de 2026 (tesis, Android, fases A–G) | no son pruebas de función; las capturas viven en `_evidencia/` |
| `04-diagrams/schematic-export.spec.ts` | exportar el esquemático con la barra antigua | C5 (exportar esquemático) |
