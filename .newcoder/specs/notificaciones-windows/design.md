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
- Las tareas de una copia se cortan al cerrarla, también con `cx.spawn(fn, { owner: null })` (comprobado en T1).
- Un aviso que sigue abierto muestra un recuadro, aunque no dibuje nada, y `frame: "none"` no lo quita (comprobado en T1).
- Una copia en `floating` recibe `props().float`, vive mientras el layout está activo y puede ocupar 0 × 0 (comprobado en T1).
- El código de módulo se comparte entre copias, así que puede guardar estado común.
- `exec()` devuelve la salida solo cuando el programa termina. No sirve para saber que la notificación ya se mostró mientras el proceso sigue esperando el clic.
- `herdr-app check` ejecuta `init()` de verdad. `checking()` permite evitar efectos secundarios.
- Los iconos de serie son SVG, un formato que esta versión no lleva a Windows (ver D10).

**Hechos de Windows ya comprobados** (en `AGENTS.md`): WinRT desde `powershell.exe` 5.1 con `-MTA`, compilación con `CSharpCodeProvider`, una sola escucha para todas las notificaciones, y clic con la ventana minimizada desde el Centro de notificaciones mediante un activador COM.

**Resultados de T1** (en `AGENTS.md`). Dos supuestos fallaron y cambiaron el diseño: la tarea con `owner: null` se corta (D1), y el evento `Activated` no llega desde el Centro de notificaciones (D6). Los demás se confirmaron.

## Arquitectura

El sistema tiene cuatro piezas:

- La **copia de aviso** es la que herdr-app abre con cada notificación. Solo pasa los datos y se cierra.
- La **copia fija** vive en `floating`, no se ve y hace el trabajo.
- El **lanzador** entrega la notificación al proceso de escucha y devuelve si Windows la aceptó.
- El **proceso de escucha** es único: muestra todas las notificaciones y atiende sus clics.

```mermaid
sequenceDiagram
    participant H as herdr-app
    participant A as Copia de aviso
    participant F as Copia fija
    participant L as Lanzador (toast.ps1)
    participant E as Escucha única (toast.ps1)
    participant W as Windows

    H->>A: overlay con props()
    A->>F: datos en la cola
    A->>H: closeOverlay()
    F->>L: exec(powershell.exe, carga)
    opt No hay escucha
        L->>E: inicia proceso independiente
    end
    L->>E: carga por la canalización
    E->>W: ToastNotifier.Show
    alt Windows la acepta
        E-->>L: ok
        L-->>F: código 0
        W-->>E: Activate del activador COM (clic)
        E->>H: ventana al frente
        E->>H: herdr-app do acción
    else Falla
        E-->>L: fail, o sin respuesta
        L-->>F: código distinto de 0
        F->>H: marca y notify() con los datos originales
        H->>A: overlay nuevo
        A->>A: dibuja el aviso interno
    end
```

**Flujo normal**

1. `init()` mira `props()`. Con `float` es la copia fija; en otro caso es una copia de aviso.
2. La copia de aviso copia `props()`. Si la notificación está marcada para el aviso interno, la dibuja y termina.
3. En otro caso deja los datos en la cola y cierra el overlay en el propio `init()`. No se ve ningún recuadro.
4. La copia fija consulta la cola cada 100 ms, sanea y codifica los datos y ejecuta el lanzador. Las entregas no se esperan unas a otras.
5. La escucha muestra la notificación, espera 500 ms por si llega `Failed` y responde `ok`.

**Sin copia fija**

- Si el layout tiene la clave `toast` pero no el bloque flotante, la copia de aviso hace la entrega ella misma y se cierra al conocer el resultado.
- Funciona igual, pero Herdr muestra un recuadro vacío durante cerca de un segundo.

**Recuperación**

- Cualquier fallo (`exec` rechazado, código distinto de 0 o error al preparar la carga) lleva al mismo punto: el mod marca la notificación y vuelve a publicarla con `notify()`.
- La marca caduca a los 5 s si nadie la consume. La copia nueva la consume y dibuja el aviso interno. Así recibe su `timeout` completo y no se forma un bucle.
- Al cerrarse la copia fija (por ejemplo, al cambiar de layout), vuelve a publicar como aviso interno lo que quede en la cola sin empezar.
- Si `platform` no es `windows`, el mod dibuja directamente el aviso interno.

**Clic**

- La escucha pasa primero la ventana al frente y después ejecuta la acción de esa notificación. Un fallo de la acción no afecta al foco.
- Solo el activador COM ejecuta acciones. El evento `Activated` del objeto puede llegar además con el mismo clic, y se ignora para no repetir la acción. `Dismissed` nunca ejecuta nada.
- Cada notificación caduca a los 30 minutos. La escucha termina cinco segundos después de quedarse sin ninguna pendiente.

## Componentes

| Componente | Responsabilidad | Ubicación |
|---|---|---|
| Vista del mod | Distinguir la copia fija de la de aviso, mantener la cola, cerrar el overlay, lanzar la entrega y recuperar los fallos. Con `checking()` no ejecuta nada. | `mods/windows-toast/main.js` |
| Preparación de datos | Funciones puras: sanear y recortar textos, normalizar nivel y duración, validar el icono, codificar la carga y calcular la firma. No importa `herdr`. | `mods/windows-toast/payload.js` |
| Aviso interno | Reproducir el aspecto y el clic del mod de serie `toast`, incluido el caso `needs login` con su botón de copiar. | `mods/windows-toast/internal-toast.js` |
| Lanzador | Entregar la carga a la escucha, iniciarla si no existe y devolver el resultado como código de salida. | `mods/windows-toast/toast.ps1`, modo `launch` |
| Proceso de escucha | Compilar el código C#, garantizar que solo hay uno, atender la canalización y terminar cuando no quedan notificaciones. | `mods/windows-toast/toast.ps1`, modo `listen` |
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

- `internalOnce: Map<firma, momentos>` a nivel de módulo, con un momento por marca. La firma es el JSON de `title`, `body`, `level`, `icon`, `action` y `timeout`, en orden fijo, con las claves de la acción ordenadas y el nivel `info` si falta.
- No se guarda el contenido de las notificaciones en disco.

## Interfaces

**Activación en un layout personal**

```json
{
  "id": "root", "type": "row", "children": [],
  "toast": "windows-toast",
  "floating": [
    { "id": "windows-toast", "content": { "mod": "windows-toast" }, "edge": "bottom", "align": "end" }
  ]
}
```

Es un ejemplo parcial: la clave y el bloque se añaden a la raíz del layout existente, sin quitar otros bloques de `floating`.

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
], { timeout: 30000 })
```

| Código | Significado | Respuesta del mod |
|---|---|---|
| `0` | Windows aceptó la notificación | Ninguna |
| `1` | Windows no pudo mostrarla | Aviso interno |
| `2` | La escucha no respondió en 10 s, o en 16 s si había que arrancarla | Aviso interno |
| Otro o rechazo | Error de PowerShell o de `exec` | Aviso interno |

El motivo se escribe en `stderr` y el mod lo pasa a `console.log`, sin título ni texto.

**Del lanzador a la escucha**

- Canalización con nombre `herdr-windows-toast-<sesión>`, con acceso solo para el usuario actual. Si cambian los ficheros del mod, la escucha termina en un segundo y la siguiente entrega inicia la versión nueva. No hay una escucha por versión, porque compartirían la clave del registro.
- Cada conexión lleva una petición: `show <id> <carga>` o `cancel <id>`.
- La respuesta es `ok` o `fail <motivo>`, sin el título ni el texto.
- Si nadie acepta la conexión, el lanzador inicia la escucha con `Start-Process`, ventana oculta y sin redirecciones, y reintenta la conexión. La escucha no debe heredar los canales de salida, porque `exec` podría quedarse esperando.
- La escucha arranca con `-MTA`, porque atiende cada conexión en un subproceso distinto (comprobado en T1).
- Un mutex con el mismo nombre garantiza una sola escucha. Si dos lanzadores la inician a la vez, la segunda termina y ambos usan la primera.
- El plazo total es de 10 s, o de 16 s si el lanzador ha tenido que arrancar la escucha: con el equipo cargado se han medido arranques de hasta 9,5 s. Incluye la escritura, que se bloquea si la escucha no lee. Si vence, el lanzador cancela esa notificación por la canalización antes de declarar el fallo.
- Al terminar, la escucha deja de aceptar conexiones y libera el mutex antes de salir. Un lanzador que llegue en ese momento no conecta e inicia otra.

**De la escucha a Windows**

- Identidad propia: AppUserModelID `Herdr.WindowsToast`. La escucha crea al arrancar `HKCU\Software\Classes\AppUserModelId\Herdr.WindowsToast` con `DisplayName` = `Herdr` y `CustomActivator` = el CLSID del mod, y la borra al terminar. Si no puede crearla, responde `fail`.
- La clase del activador se registra solo en el proceso, con `RegisterTypeForComClients`. No se registra ningún ejecutable (`LocalServer32`), así que Windows no puede arrancar nada por su cuenta.
- El atributo `launch` lleva solo un identificador aleatorio. La acción se busca en la memoria de la escucha; un identificador desconocido no ejecuta nada.
- Plantilla fija `ToastGeneric`. Título y texto se añaden con `CreateTextNode`; los atributos, con `SetAttribute`.
- `<audio silent="true"/>` siempre.
- `duration` en `toast` y el icono como `appLogoOverride`.
- `ExpirationTime` es de 30 minutos.
- Antes de mostrar se consulta `Setting`. El error `0x80070490` se ignora; un valor distinto de `Enabled` es un fallo.

| Evento | Respuesta |
|---|---|
| `Activate` del activador COM | Ventana al frente, acción si existe y deja de estar pendiente |
| `Dismissed`, con cualquier motivo | Sigue esperando, sin acción: puede estar en el Centro de notificaciones, también si se cerró con la X |
| `Failed` antes de señalar | Señal `fail` |
| Falta en el Centro de notificaciones cinco segundos, o treinta si no ha llegado `Dismissed` | Deja de estar pendiente. Se comprueba cada segundo con `History` |
| Fin de herdr-app o cambio en los ficheros del mod | Retira todas las notificaciones y termina |
| 30 minutos | Retira esa notificación |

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
- **Instalación:** copiar `mods/windows-toast/` a `~/.config/herdr-app/mods/` y añadir la clave `toast` y el bloque flotante a un layout personal. No se piden permisos de administrador. Mientras hay notificaciones pendientes existe una clave propia en `HKCU`, que la escucha borra al terminar.
- **Desinstalación:** quitar la clave `toast`, el bloque flotante y la carpeta. Si la escucha se cerró de golpe, puede quedar la clave `HKCU\Software\Classes\AppUserModelId\Herdr.WindowsToast`, que se puede borrar a mano.
- **Archivos PowerShell:** se guardan solo con ASCII, porque PowerShell 5.1 no interpreta como UTF-8 un script sin BOM.
- **Verificación automática:** `herdr-app check mods/windows-toast` y `node --test tests/payload.test.mjs`. Node solo se usa en desarrollo.
- **Verificación en la aplicación:** seguir `tests/manual.md`, porque `check` no cubre los estados asíncronos.
- **Publicación:** repositorio público con el topic `herdr-mod`, más `RECIPE.md` y `preview.png` en la raíz. La receta debe avisar de que el mod ejecuta PowerShell, compila C# en local y lee iconos de fuera de su carpeta.

## Decisiones

**D1. Cerrar el aviso al instante y trabajar en una copia fija del mod**
- *Descartado:* seguir en una tarea con `owner: null`. T1 demostró que se corta al cerrar la copia.
- *Descartado como vía principal:* mantener el overlay abierto hasta conocer el resultado, porque se ve un recuadro vacío. Queda como respaldo si falta la copia fija.
- *Coste:* un bloque más en el layout al instalar.

**D2. Volver a publicar con `notify()` cuando Windows falla**
- *Descartado:* abrir el mod `toast` con `openOverlay()`. Sería un diálogo, un popup o una ventana, sin la posición ni la caducidad de una notificación.
- La marca por firma evita el bucle sin añadir campos que `notify()` no declara.

**D3. Incluir una copia del aviso interno**
- *Descartado:* importar `../toast/main.js`. La guía solo documenta módulos propios del mod y no se ha encontrado ningún mod instalado que importe de otro.
- *Coste:* hay que revisar la copia cuando cambie el mod de serie.

**D4. Separar lanzador y proceso de escucha**
- *Descartado:* un único proceso dentro de `exec()`. El mod no sabría a tiempo si hubo éxito, y el límite de 10 minutos acortaría la vida del clic.
- T1 confirmó que la escucha sobrevive al `exec` que la inicia.

**D5. Una sola escucha para todas las notificaciones, con 30 minutos de vida por notificación**
- *Descartado:* un proceso por notificación. T1 midió unos 90 MB en cada uno, cerca de 1,8 GB con 20 pendientes.
- *Descartado:* una escucha residente. Ocuparía memoria sin notificaciones pendientes.
- *Descartado:* esperar el clic sin límite.
- *Consecuencia:* pasados 30 minutos, la notificación desaparece del Centro de notificaciones.

**D6. Atender el clic con un activador COM, registrado mientras vive la escucha**
- *Descartado:* el evento `Activated` del objeto. T1 demostró que no llega si se pulsa en el Centro de notificaciones.
- *Descartado:* un protocolo URL. También modifica el registro, y otra aplicación o una página web podría invocarlo sin un clic en la notificación.
- *Descartado:* un registro permanente con `LocalServer32`. Permitiría clics sin proceso vivo, pero dejaría instalado un ejecutable que Windows puede arrancar.
- *Consecuencia:* Windows trata estas notificaciones como una aplicación propia, llamada «Herdr», con sus ajustes.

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

**D11. Compilar el C# cada vez que arranca la escucha**
- *Descartado:* guardar una DLL. Ahorraría unos 0,2 s, pero obliga a gestionar versiones y deja un binario en disco.

## Riesgos

| Riesgo | Mitigación |
|---|---|
| Falta la copia fija en el layout | Entregar desde la copia de aviso y explicar en el README el recuadro vacío. |
| La copia fija se cierra durante una entrega (cambio de layout) | Volver a publicar lo que siga en la cola. Una entrega ya iniciada continúa, pero si Windows falla en ese instante no se recupera. |
| Windows no permite pasar la ventana al frente | Pedir el foco dentro de `Activate`, antes de ejecutar la acción, y probar ventana normal, minimizada y maximizada. |
| `Failed` llega después de los 500 ms y se pierde el aviso | Consultar antes `Setting`, provocar fallos en las pruebas y ajustar el margen con los resultados. |
| El plazo vence justo al mostrar la notificación y aparece un duplicado | Cancelar la notificación en la escucha antes de recuperar. En la ventana residual se prefiere un duplicado a una pérdida. |
| herdr-app se cierra o el mod se recarga durante la entrega | Limitación aceptada: no queda quien muestre el aviso interno si Windows falla en ese instante. |
| Una directiva de empresa bloquea PowerShell o la compilación | El lanzador falla y se muestra el aviso interno. |
| La escucha única falla y afecta a todas las pendientes | Las ya mostradas pierden el clic; la siguiente entrega inicia otra escucha. Aislar los errores de cada notificación para que no la detengan. |
| Otro programa del mismo usuario escribe en la canalización | Limitar el acceso al usuario actual. No gana permisos: ya puede ejecutar `herdr-app do`. |
| El arranque de dos procesos retrasa el aviso | Medirlo en la prueba inicial. |
| Un texto intenta inyectar código, marcado o argumentos | Carga codificada, nodos de texto, ejecución sin shell y pruebas con los caracteres de R6.1. |
| Un icono provoca acceso a la red | Rechazar URL y rutas UNC. |
| Dos notificaciones idénticas coinciden durante una recuperación | Hay una marca por notificación. Pueden intercambiar la vía, pero cada una conserva una entrega. |
| Hay varias ventanas o instancias de herdr-app | Se da soporte a la instancia habitual. La acción hereda `HERDR_APP_HOME`; el foco puede elegir otra ventana, y se documenta. |
| Herdr está instalado en otra ruta | Comprobar que el ejecutable existe y usar el aviso interno si falta. Repetir las pruebas con cada versión importante. |
| La escucha se cierra de golpe y deja la clave en el registro | No tiene efecto sin proceso. La siguiente escucha la reutiliza y la borra al terminar. |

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
| R5.6 | Notificación nativa (solo el activador COM ejecuta la acción) |
| R6.1 | Preparación de datos, Lanzador, Notificación nativa |
| R6.2 | Preparación de datos, Lanzador, Proceso de escucha |
| R6.3 | Notificación nativa (`CreateTextNode`) |
| R6.4 | Preparación de datos, Vista del mod, Aviso interno |
| R7.1 | Notificación nativa (`silent="true"`) |
| R7.2 | Vista del mod (no llama a `playSound` ni cambia `settings.json`) |
| Transversal | Pruebas automáticas, Pruebas manuales, Publicación |
