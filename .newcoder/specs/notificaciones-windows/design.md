---
status: approved
approved_by: Jose Manuel Aceituno
approved_at: 2026-12-27
approved_with: claude-code
spec: notificaciones-windows
owners: [Jose Manuel Aceituno]
---

# Diseño: notificaciones-windows

## Contexto

El repositorio aún no tiene código: solo la spec y la configuración. El diseño crea el mod `windows-toast` y los archivos para publicarlo.

**Hechos de herdr-app que condicionan el diseño** (guía, tipos y mod de serie `toast`):

- El layout elige con `"toast": "windows-toast"` qué mod muestra las notificaciones, tanto las de Herdr como las de `notify()`. Cada una abre una copia del mod en un overlay.
- La guía pide que un mod que delega en el sistema cierre su overlay enseguida.
- Las tareas de una copia se cancelan al cerrarla. Según `gpui-kit.d.ts`, `cx.spawn(fn, { owner: null })` crea una tarea que sobrevive a todas las vistas.
- El código de módulo se comparte entre copias, así que puede guardar estado común.
- `exec()` devuelve la salida solo cuando el programa termina. No sirve para saber que la notificación ya se mostró mientras el proceso sigue esperando el clic.
- `herdr-app check` ejecuta `init()` de verdad. `checking()` permite evitar efectos secundarios.
- Los iconos de serie son SVG, un formato que esta versión no lleva a Windows (ver D10).

**Hechos de Windows ya comprobados** (en `AGENTS.md`): AppUserModelID igual a la ruta del ejecutable, WinRT desde `powershell.exe` 5.1, compilación con `CSharpCodeProvider`, y foco y `agent.focus` desde el evento `Activated`.

**Pendiente de comprobar.** Esto debe resolverse en la primera tarea, antes de construir el resto:

1. Una tarea con `owner: null` sigue viva tras `closeOverlay` y puede llamar a `exec` y `notify`.
2. El proceso de escucha sobrevive al final del `exec` que lo lanzó.
3. El clic funciona con la ventana minimizada.
4. `herdr-app do <comando> '<json>'` ejecuta la acción con sus argumentos.
5. Con No molestar activo, Windows acepta la notificación sin emitir `Failed`.

## Arquitectura

El sistema tiene tres piezas: el **mod** decide la vía, el **lanzador** confirma si Windows aceptó la notificación y el **proceso de escucha** la muestra y atiende el clic. Lanzador y escucha son dos modos del mismo script.

```mermaid
sequenceDiagram
    participant H as herdr-app
    participant M as Mod windows-toast
    participant L as Lanzador (toast.ps1)
    participant E as Escucha (toast.ps1)
    participant W as Windows

    H->>M: overlay con props()
    M->>M: captura props y prepara la carga
    M->>H: closeOverlay()
    M->>L: exec(powershell.exe, carga)
    L->>E: inicia proceso independiente
    E->>W: ToastNotifier.Show
    alt Windows la acepta
        E-->>L: evento ok
        L-->>M: código 0
        W-->>E: Activated (clic)
        E->>H: ventana al frente
        E->>H: herdr-app do acción
    else Falla
        E-->>L: evento fail o fin del proceso
        L-->>M: código distinto de 0
        M->>H: marca y notify() con los datos originales
        H->>M: overlay nuevo
        M->>M: dibuja el aviso interno
    end
```

**Flujo normal**

1. `init()` copia `props()`. Si la notificación está marcada para el aviso interno, la dibuja y termina.
2. En otro caso, inicia una tarea con `owner: null` y cierra el overlay. No se dibuja contenido.
3. La tarea sanea los datos, los codifica y ejecuta el lanzador.
4. El lanzador inicia la escucha y espera su señal.
5. La escucha construye la notificación, la muestra y espera 500 ms por si llega `Failed`. Después señala `ok`.

**Recuperación**

- Cualquier fallo (`exec` rechazado, código distinto de 0 o error al preparar la carga) lleva al mismo punto: el mod marca la notificación y vuelve a publicarla con `notify()`.
- La copia nueva consume la marca y dibuja el aviso interno. Así recibe su `timeout` completo y no se forma un bucle.
- Si `platform` no es `windows`, el mod dibuja directamente el aviso interno.

**Clic**

- La escucha pasa primero la ventana al frente y después ejecuta la acción. Un fallo de la acción no afecta al foco.
- Solo `Activated` ejecuta acciones. `Dismissed` nunca lo hace.
- La escucha vive como máximo 30 minutos y la notificación caduca al mismo tiempo. No debería quedar en el Centro de notificaciones sin un proceso que atienda el clic.

## Componentes

| Componente | Responsabilidad | Ubicación |
|---|---|---|
| Vista del mod | Capturar `props()`, elegir la vía, cerrar el overlay, lanzar la entrega y recuperar los fallos. Con `checking()` no ejecuta nada. | `mods/windows-toast/main.js` |
| Preparación de datos | Funciones puras: sanear y recortar textos, normalizar nivel y duración, validar el icono, codificar la carga y calcular la firma. No importa `herdr`. | `mods/windows-toast/payload.js` |
| Aviso interno | Reproducir el aspecto y el clic del mod de serie `toast`, incluidos `fitHeight` y el caso `needs login` con su botón de copiar. | `mods/windows-toast/internal-toast.js` |
| Lanzador | Iniciar la escucha, esperar su señal y devolver el resultado como código de salida. | `mods/windows-toast/toast.ps1`, modo `launch` |
| Proceso de escucha | Compilar el código C#, señalar el resultado y controlar su propia vida. | `mods/windows-toast/toast.ps1`, modo `listen` |
| Notificación nativa | Crear el XML con DOM, mostrarlo, recibir eventos, pasar la ventana al frente y ejecutar la acción. | `mods/windows-toast/ToastHost.cs` |
| Manifiesto | Declarar `{ "place": "none" }` para que el mod no se acople al layout. | `mods/windows-toast/mod.json` |
| Pruebas automáticas | Comprobar la preparación de datos, incluida la validación del icono. | `tests/payload.test.mjs` |
| Pruebas manuales | Guion para clic, No molestar, minimizado, fallos y duplicados. | `tests/manual.md` |
| Publicación | Receta, instrucciones de activación y captura. | `RECIPE.md`, `preview.png` |

## Modelos de datos

**Notificación recibida** (`props()`)

| Campo | Tipo | Uso |
|---|---|---|
| `title`, `body` | `string`, opcionales al leer | Texto literal |
| `level` | `info`, `success`, `warning`, `error` | Texto de atribución |
| `icon` | ruta relativa a `appHome()` o absoluta | Imagen de la notificación |
| `action` | `{ name, args? }` | Comando al hacer clic |
| `timeout` | milisegundos | Duración corta o larga |
| `overlay` | `string` | Solo para cerrar el overlay |
| `fitHeight` | `boolean` | Solo para el aviso interno |

**Carga enviada al script**

```json
{
  "v": 1,
  "title": "Claude Code finished",
  "body": "fix login",
  "level": "success",
  "icon": "C:\\Users\\ana\\.config\\herdr-app\\icons\\agente.png",
  "duration": "short",
  "action": { "name": "agent.focus", "args": { "terminal": "t7" } }
}
```

Los campos ausentes se omiten. La carga viaja como `encodeURIComponent(JSON.stringify(carga))`: solo contiene ASCII, sin espacios ni comillas.

**Normalización**

- **Textos:** se eliminan los controles no válidos en XML 1.0, los sustitutos sueltos y `U+FFFE`/`U+FFFF`. Se conservan saltos de línea, tabuladores y emojis.
- **Longitud:** el título se limita a 150 caracteres y el texto a 900, con `…` al recortar. El objetivo es no superar el límite de 5 KB de Windows.
- **Contenido vacío:** si no queda título ni texto tras sanear, se usa el aviso interno con los datos originales.
- **Nivel:** `Info`, `Success`, `Warning` o `Error` como atribución. Si falta o es desconocido, se omite.
- **Duración:** `long` si `timeout` supera 7000 ms; `short` en los demás casos y si falta o no es válido.
- **Carga excesiva:** si la carga codificada supera 24 000 caracteres, se usa el aviso interno.

**Estado en memoria**

- `internalOnce: Map<firma, contador>` a nivel de módulo. La firma es el JSON de los campos `title`, `body`, `level`, `icon`, `action` y `timeout`, en orden fijo.
- No se guarda el contenido de las notificaciones en disco.

## Interfaces

**Activación en un layout personal**

```json
{ "id": "root", "type": "row", "toast": "windows-toast", "children": [] }
```

Es un ejemplo parcial: la clave se añade a la raíz del layout existente.

**Módulos JavaScript**

```js
// payload.js
buildPayload(props, appHome)  // → objeto; lanza un error si no se puede representar
encodePayload(payload)        // → string ASCII
signature(props)              // → string
markInternal(props)           // incrementa la marca
takeInternal(props)           // → boolean; consume una marca
```

**Del mod al lanzador**

```js
exec("powershell.exe", [
  "-NoProfile", "-NonInteractive", "-ExecutionPolicy", "Bypass",
  "-File", `${appHome()}/mods/windows-toast/toast.ps1`,
  "-Mode", "launch", "-Payload", encoded,
], { timeout: 20000 })
```

| Código | Significado | Respuesta del mod |
|---|---|---|
| `0` | Windows aceptó la notificación | Ninguna |
| `1` | Windows no pudo mostrarla | Aviso interno |
| `2` | La escucha no respondió en 10 s | Aviso interno |
| Otro o rechazo | Error de PowerShell o de `exec` | Aviso interno |

El motivo se escribe en `stderr` y el mod lo pasa a `console.log`, sin título ni texto.

**Del lanzador a la escucha**

- `Start-Process` con ventana oculta y sin redirecciones. La escucha no debe heredar los canales de salida, porque `exec` podría quedarse esperando.
- Dos eventos con nombre, `Local\herdr-windows-toast-<guid>-ok` y `-fail`. El `guid` es nuevo en cada envío.
- El lanzador espera cualquiera de los eventos o el final del proceso. Si vence el plazo, termina la escucha y vuelve a mirar `ok` antes de declarar el fallo.

**De la escucha a Windows**

- Plantilla fija `ToastGeneric`. Título y texto se añaden con `CreateTextNode`; los atributos, con `SetAttribute`.
- `<audio silent="true"/>` siempre.
- `duration` en `toast` y el icono como `appLogoOverride`.
- `ExpirationTime` coincide con el fin de la escucha.
- Antes de mostrar se consulta `Setting`. El error `0x80070490` se ignora; un valor distinto de `Enabled` es un fallo.

| Evento | Respuesta |
|---|---|
| `Activated` | Ventana al frente, acción si existe y fin |
| `Dismissed: UserCanceled` o `ApplicationHidden` | Fin, sin acción |
| `Dismissed: TimedOut` | Sigue esperando: puede estar en el Centro de notificaciones |
| `Failed` antes de señalar | Señal `fail` |
| Fin de herdr-app o 30 minutos | Retira la notificación y termina |

**De la escucha a herdr-app**

- **Foco:** localiza el proceso de `herdr-app.exe` con ventana principal, usa `ShowWindow(SW_RESTORE)` si está minimizada y después `SetForegroundWindow`.
- **Acción:** ejecuta `herdr-app.exe do <name> <json>` con `ProcessStartInfo`, sin shell y con las comillas escapadas según las reglas de Windows. Omite el JSON si no hay argumentos.
- **Agente:** `agent.focus` con `terminal` no necesita un tratamiento especial.

**Iconos**

- Se aceptan archivos locales PNG, JPG y GIF. Se rechazan URL y rutas UNC.
- Cualquier otro formato, incluido SVG, o un archivo que no existe hace que se omita el icono. La notificación se muestra igual (R3.4).

## Infraestructura

- **Requisitos:** Windows 11, herdr-app instalado en `%LOCALAPPDATA%\Programs\herdr-app\` y `powershell.exe` 5.1. La comprobación previa se hizo con herdr-app 0.1.21.
- **Dependencias:** ninguna que instalar. Se usan .NET Framework y los `.winmd` incluidos en Windows.
- **Instalación:** copiar `mods/windows-toast/` a `~/.config/herdr-app/mods/` y añadir la clave `toast` a un layout personal. No se registra nada en Windows ni se piden permisos de administrador.
- **Desinstalación:** quitar la clave y la carpeta.
- **Archivos PowerShell:** se guardan solo con ASCII, porque PowerShell 5.1 no interpreta como UTF-8 un script sin BOM.
- **Verificación automática:** `herdr-app check mods/windows-toast` y `node --test tests/payload.test.mjs`. Node solo se usa en desarrollo.
- **Verificación en la aplicación:** seguir `tests/manual.md`, porque `check` no cubre los estados asíncronos.
- **Publicación:** repositorio público con el topic `herdr-mod`, más `RECIPE.md` y `preview.png` en la raíz. La receta debe avisar de que el mod ejecuta PowerShell, compila C# en local y lee iconos de fuera de su carpeta.

## Decisiones

**D1. Cerrar el overlay al instante y seguir en una tarea con `owner: null`**
- *Descartado:* mantener abierto un overlay vacío hasta conocer el resultado. Podría verse un marco vacío y el overlay podría caducar antes de detectar un fallo.
- *Alternativa si falla la prueba 1:* usar ese overlay vacío, aceptando el posible marco.

**D2. Volver a publicar con `notify()` cuando Windows falla**
- *Descartado:* abrir el mod `toast` con `openOverlay()`. Sería un diálogo, un popup o una ventana, sin la posición ni la caducidad de una notificación.
- La marca por firma evita el bucle sin añadir campos que `notify()` no declara.

**D3. Incluir una copia del aviso interno**
- *Descartado:* importar `../toast/main.js`. La guía solo documenta módulos propios del mod y no se ha encontrado ningún mod instalado que importe de otro.
- *Coste:* hay que revisar la copia cuando cambie el mod de serie.

**D4. Separar lanzador y proceso de escucha**
- *Descartado:* un único proceso dentro de `exec()`. El mod no sabría a tiempo si hubo éxito, y el límite de 10 minutos acortaría la vida del clic.
- *Alternativa si falla la prueba 2:* un único proceso que avise mediante un archivo temporal sin contenido de la notificación, con vida inferior a 10 minutos.

**D5. Un proceso por notificación, con 30 minutos de vida**
- *Descartado:* un servicio residente compartido. Ahorraría memoria con muchas notificaciones, pero exige cola, arranque único y recuperación.
- *Descartado:* esperar sin límite, porque acumularía procesos.
- *Consecuencia:* pasados 30 minutos, la notificación desaparece del Centro de notificaciones.

**D6. Atender el clic con el evento `Activated`**
- *Descartado:* registrar un protocolo URL o un activador COM. Funcionaría sin un proceso vivo, pero modifica el registro. Además, otra aplicación podría invocar el protocolo sin un clic en la notificación.

**D7. Ejecutar la acción con `herdr-app do`**
- *Descartado:* usar `run()` desde el mod. Exigiría un canal de vuelta desde Windows y que el mod siguiera cargado.
- *Diferencia:* `do` no pregunta por los argumentos que falten. En ese caso la acción falla y la ventana queda al frente.

**D8. Pasar los datos codificados como un único argumento**
- *Descartado:* insertarlos en `-Command`, porque el texto podría ejecutarse como código.
- *Descartado:* un archivo temporal, porque dejaría el contenido en disco.

**D9. Mostrar el nivel como texto de atribución**
- *Descartado:* usar un icono por nivel, porque competiría con el icono recibido.
- *Descartado:* el escenario `urgent` para errores, porque podría saltarse No molestar.
- Las etiquetas van en inglés, como los textos del aviso de serie.

**D10. Omitir los iconos SVG en esta versión**
- *Descartado:* convertirlos en local con un conversor propio. Es mucho código para un detalle visual y no cubriría todos los iconos de serie. Puede añadirse más adelante.
- *Descartado:* distribuir PNG de los iconos de serie. Quedarían desfasados y no cubrirían iconos personales.
- *Consecuencia:* las notificaciones de los agentes salen a nombre de Herdr, sin el icono del agente, como permite R3.4.

**D11. Compilar el C# en cada ejecución**
- *Descartado:* guardar una DLL. Ahorraría unos 0,2 s, pero obliga a gestionar versiones y deja un binario en disco.

## Riesgos

| Riesgo | Mitigación |
|---|---|
| La tarea con `owner: null` no sobrevive al cierre | Probarlo primero. Si falla, aplicar la alternativa de D1. |
| `exec` termina también los procesos hijos | Probarlo primero. Si falla, aplicar la alternativa de D4. |
| Windows no permite pasar la ventana al frente, o falla si está minimizada | Pedir el foco dentro de `Activated`, antes de ejecutar la acción, y probar ventana normal, minimizada y maximizada. |
| `Failed` llega después de los 500 ms y se pierde el aviso | Consultar antes `Setting`, provocar fallos en las pruebas y ajustar el margen con los resultados. |
| El plazo vence justo al mostrar la notificación y aparece un duplicado | Terminar la escucha y volver a consultar `ok` antes de recuperar. En la ventana residual se prefiere un duplicado a una pérdida. |
| herdr-app se cierra o el mod se recarga durante la entrega | Limitación aceptada: no queda quien muestre el aviso interno si Windows falla en ese instante. |
| Una directiva de empresa bloquea PowerShell o la compilación | El lanzador falla y se muestra el aviso interno. |
| Muchas notificaciones acumulan procesos de PowerShell | Terminar al hacer clic, descartar, cerrar Herdr o cumplir 30 minutos. Medir la memoria con 20 notificaciones y reconsiderar D5 si es excesiva. |
| El arranque de dos procesos retrasa el aviso | Medirlo en la prueba inicial. |
| Un texto intenta inyectar código, marcado o argumentos | Carga codificada, nodos de texto, ejecución sin shell y pruebas con los caracteres de R6.1. |
| Un icono provoca acceso a la red | Rechazar URL y rutas UNC. |
| Dos notificaciones idénticas coinciden durante una recuperación | La marca es un contador. Pueden intercambiar la vía, pero cada una conserva una entrega. |
| Hay varias ventanas o instancias de herdr-app | Se da soporte a la instancia habitual. La acción hereda `HERDR_APP_HOME`; el foco puede elegir otra ventana, y se documenta. |
| Herdr está instalado en otra ruta o cambia su AppUserModelID | Comprobar que el ejecutable existe y usar el aviso interno si falta. Repetir las pruebas con cada versión importante. |

## Trazabilidad

| Requisito | Componentes |
|---|---|
| R1.1 | Vista del mod, Lanzador, Proceso de escucha, Notificación nativa |
| R1.2 | Vista del mod, Lanzador, Proceso de escucha, Notificación nativa |
| R1.3 | Vista del mod, Lanzador, Proceso de escucha, Notificación nativa |
| R1.4 | Preparación de datos, Notificación nativa |
| R2.1 | Vista del mod, Manifiesto |
| R2.2 | Manifiesto, Vista del mod (solo actúa cuando herdr-app la abre) |
| R3.1 | Preparación de datos, Notificación nativa |
| R3.2 | Preparación de datos, Notificación nativa |
| R3.3 | Preparación de datos, Notificación nativa |
| R3.4 | Preparación de datos, Notificación nativa |
| R3.5 | Preparación de datos, Notificación nativa |
| R4.1 | Vista del mod, Lanzador |
| R4.2 | Vista del mod, Aviso interno |
| R4.3 | Vista del mod, Lanzador, Proceso de escucha |
| R4.4 | Proceso de escucha, Notificación nativa |
| R5.1 | Notificación nativa, Proceso de escucha |
| R5.2 | Notificación nativa, Proceso de escucha |
| R5.3 | Notificación nativa (`agent.focus`) |
| R5.4 | Preparación de datos, Notificación nativa |
| R5.5 | Notificación nativa (foco antes de la acción) |
| R5.6 | Notificación nativa (solo `Activated` ejecuta la acción) |
| R6.1 | Preparación de datos, Lanzador, Notificación nativa |
| R6.2 | Preparación de datos, Lanzador, Proceso de escucha |
| R6.3 | Notificación nativa (`CreateTextNode`) |
| R6.4 | Preparación de datos, Vista del mod, Aviso interno |
| R7.1 | Notificación nativa (`silent="true"`) |
| R7.2 | Vista del mod (no llama a `playSound` ni cambia `settings.json`) |
| Transversal | Pruebas automáticas, Pruebas manuales, Publicación |
