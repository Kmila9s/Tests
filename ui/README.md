# Guardianes de la UI

Dos scripts de Node (18+, sin dependencias) que `Tests/run-all.sh` corre justo después del de «silent catches». Se ejecutan desde la raíz del checkout. Los dos salen con 0 si todo está bien, con 1 si algo falla y con 2 si hay un error de uso o de lectura.

## `fixed_sizes.mjs`: candado de la regla 29

La regla 29 del handoff pide una UI sin tamaños fijos: se usan `rem`, `%`, `fr`, `clamp()` o `cqi`, y `em` en `@media` y `@container`. Las únicas excepciones son `0`, `1px` y `var(--tap)`. El script cuenta los px que quedan en `App/Kmila/Kmila.Shared` y no deja que un archivo tenga más que su línea base. Así la migración solo puede bajar el número.

Qué se cuenta:

- `wwwroot/css/*.css`, `wwwroot/app.css` y todo `*.razor.css`;
- los atributos `style="…"` de los `.razor`, también los interpolados (`@(ancho)px`);
- las cadenas de C# de los `.razor` (en `@code`, en `@{ }` y en las expresiones `@(…)`) y de los `.cs`: `"12px"`, `$"{x}px"` y una cadena que empieza con `px` (`.Append(x).Append("px;")`).

No cuentan `0px`, `1px` ni `-1px`, ni lo que esté en comentarios (`/* */`, `@* *@`, `//`) o dentro de `url(…)`. Se excluyen `bin/`, `obj/`, `wwwroot/lib`, `wwwroot/bootstrap` y el contenido de lecciones (`Learn`, `Concepts`, `anatomia`, `api-docs`, `Practice`, `Templates`).

```sh
node Tests/ui/fixed_sizes.mjs                       # comprueba contra la línea base
node Tests/ui/fixed_sizes.mjs --list Components/StatusBar.razor.css   # cada px de un archivo, con línea:columna
node Tests/ui/fixed_sizes.mjs --update              # fija la línea base nueva (solo si nada subió)
node Tests/ui/fixed_sizes.mjs --root <dir>          # otra raíz que contenga App/Kmila/Kmila.Shared
```

Cuando falla, el script imprime cada px con `archivo:línea:columna`, el valor y la línea de código, y el resumen «base N → ahora M». Si el archivo ya estaba en la línea base, muestra primero los px que están en líneas cambiadas según `git diff HEAD`. Todo archivo nuevo o migrado debe quedar en 0.

### Actualizar la línea base

`fixed_sizes_baseline.json` guarda el conteo de cada archivo con px. La primera versión se generó desde la rama `v3.2.5` del repo App:

```sh
mkdir -p <tmp>/base/App/Kmila
git -C App/Kmila archive v3.2.5 Kmila.Shared | tar -x -C <tmp>/base/App/Kmila
node Tests/ui/fixed_sizes.mjs --root <tmp>/base --update
```

Cuando una migración baja px, el script lo informa y sugiere `--update`. Si se corre `--update` mientras algún archivo sube, el script se niega y dice cuál. `--update --allow-increase` acepta el aumento y lo deja escrito en la salida. Úsalo solo para un aumento aprobado.

## `contrast.mjs`: contraste WCAG de los tokens

Lee `App/Kmila/Kmila.Shared/wwwroot/css/tokens.css` (o `--file <ruta>`) y mide el contraste WCAG 2.x de los pares de `PAIRS`, que se editan al principio del script. Los mínimos son 4.5:1 para texto y 3:1 para gráficos, como bordes, foco y ondas. Se mide en los dos temas:

- **claro:** los bloques `:root` y `:root, [data-bs-theme="light"]`;
- **oscuro:** lo mismo más `[data-bs-theme="dark"]`, que sobrescribe.

El script resuelve `var()` (con respaldo) y entiende `#hex`, `rgb()`/`rgba()`, `oklch()`, `color-mix(in oklch|oklab|srgb, …)` y `transparent`. Convierte OKLCH a sRGB con las matrices de Björn Ottosson y recorta a la gama sRGB. Un color con alfa se compone sobre su fondo antes de medir; por ejemplo, `--warn` se mide sobre `--warn-bg` compuesto sobre `--panel`. Un token que no existe hace fallar el par con «token no definido».

```sh
node Tests/ui/contrast.mjs            # tabla por tema; cada falla con su motivo y la línea del token
node Tests/ui/contrast.mjs --json     # lo mismo en JSON
```
