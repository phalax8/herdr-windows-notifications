# Pruebas manuales

Lo que las pruebas automáticas no pueden ver. Antes de empezar, pasa las automáticas desde la raíz del repositorio:

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File tests/toast.tests.ps1
```

Muestran varias notificaciones y tardan entre uno y dos minutos. Si hay una escucha en marcha, terminan con código 3: espera a que acabe.

## Desde la terminal

Define esta función en PowerShell, en la raíz del repositorio:

```powershell
function Send-Toast($Title, $Body) {
  $payload = [Uri]::EscapeDataString((ConvertTo-Json @{ v = 1; title = $Title; body = $Body } -Compress))
  powershell.exe -NoProfile -ExecutionPolicy Bypass -File mods/windows-toast/toast.ps1 -Mode launch -Payload $payload
  "código $LASTEXITCODE"
}
```

Desactiva No molestar para verlas en pantalla.

| Caso | Pasos | Resultado esperado | Criterios |
|---|---|---|---|
| Título y texto | `Send-Toast 'Hola' 'Texto de prueba'` | Aparece una notificación de «Herdr» con ambos textos. Código 0 | R1.4 |
| Caracteres especiales | El comando de abajo | Se ve todo tal cual, con el emoji y el salto de línea. No se abre la calculadora | R6.1, R6.2, R6.3 |
| Sin sonido | Cualquiera de las anteriores, con el volumen activo | No suena nada | R7.1 |
| Notificaciones desactivadas | En Configuración > Sistema > Notificaciones, desactiva «Herdr» y envía una | No aparece. Código 1 y el motivo `DisabledForApplication` | R4.2 |

Caracteres especiales:

```powershell
Send-Toast '"comillas" <b>&amp;</b> $(calc)' "acento grave `` y 🚀`notra línea"
```

Los códigos 1 (carga no válida) y 2 (la escucha no contesta) los cubren las pruebas automáticas.

## En herdr-app

Instala el mod y activa una copia de tu layout. En Git Bash, desde la raíz del repositorio:

```bash
H=~/.config/herdr-app
mkdir -p "$H/mods/windows-toast"
cp mods/windows-toast/{*.js,mod.json,toast.ps1,ToastHost.cs,LICENSE-APACHE} "$H/mods/windows-toast/"
herdr-app do layout.clone '{"name":"main","as":"main-windows-toast"}'
```

Añade a la raíz de `~/.config/herdr-app/layouts/main-windows-toast.json` la clave y el bloque, sin quitar otros bloques de `floating`:

```json
"toast": "windows-toast",
"floating": [
  { "id": "windows-toast", "content": { "mod": "windows-toast" }, "edge": "bottom", "align": "end" }
]
```

Actívalo con `herdr-app do layout.switch --name main-windows-toast`.

Para simular un agente en una pestaña en segundo plano, con `RUTA` igual a la raíz del repositorio (`C:/...`) y `ESTADO` a `blocked` o `done`:

```bash
herdr-app do tab.new '{"name":"fake-agent","argv":["node","RUTA/tests/fake-agent.mjs","ESTADO"],"focus":false}'
```

| Caso | Pasos | Resultado esperado | Criterios |
|---|---|---|---|
| Un agente te necesita | Simula un agente con `blocked` | Windows muestra «fake-agent needs you» | R1.1 |
| Un agente ha terminado | Simula un agente con `done` | Windows muestra «fake-agent finished» | R1.2 |
| Otro mod | Un mod que llame a `notify({ title, body })` | Windows muestra su título y su texto | R1.3 |
| Con la clave y el bloque | Cualquiera de los anteriores | Herdr no dibuja nada | R2.1, R4.1 |
| Con la clave, sin el bloque | Quita el bloque de `floating` y repite | Windows la muestra. Herdr dibuja un recuadro vacío cerca de un segundo | R2.1 |
| Sin la clave | Vuelve a tu layout y repite | Solo aparece el aviso de Herdr | R2.2 |
| Sonidos | Un agente que termina, con los sonidos de Herdr activos | Solo suena el de Herdr | R7.2 |

### Aviso interno

Para forzarlo, cambia solo en la copia instalada de `main.js` `=== "windows"` por `=== "forzado"`, y compara con tu layout de siempre. herdr-app solo deja crecer en altura al mod `toast` de serie, así que el nuestro recorta los textos largos a una línea.

| Caso | Resultado esperado | Criterios |
|---|---|---|
| Con icono, y con nivel `error` sin icono | Mismo aspecto: icono, o punto del color del nivel | R4.2 |
| Con acción | Al pulsarlo se ejecuta y el aviso se cierra | R4.2 |
| Con `timeout: 3000` | Se cierra solo a los tres segundos | R4.2 |
| `body: "vps needs login; run hc machine login vps"` | Muestra el comando con el botón «Copy», que lo copia sin cerrar el aviso | R4.2 |

### Fallos provocados

Con la clave y el bloque activos. Después de tocar la copia instalada, espera tres segundos a que herdr-app la recargue. En todos los casos, cada notificación debe verse una sola vez en Herdr, con sus datos originales y sin repetirse.

| Caso | Pasos | Criterios |
|---|---|---|
| Script ausente | Borra `toast.ps1` de la copia instalada y envía dos notificaciones idénticas y una con todos los campos | R4.2, R4.3 |
| Error de compilación | Añade texto al final de `ToastHost.cs` en la copia instalada | R4.2, R4.3 |
| La escucha no contesta | Sin ninguna escucha en marcha, ejecuta el comando de abajo en PowerShell y envía una notificación antes de que pase un minuto. El aviso interno tarda unos 10 s | R4.2, R4.3 |
| Texto que Windows no admite | `notify({ title: "\u0001" })` | R6.4 |
| Notificaciones desactivadas | Desactiva «Herdr» en Configuración > Sistema > Notificaciones | R4.2 |

Una escucha falsa que acepta la conexión y calla:

```powershell
$n = "herdr-windows-toast-$((Get-Process -Id $PID).SessionId)"
$p = [IO.Pipes.NamedPipeServerStream]::new($n, 'InOut', 1, 'Byte', 'Asynchronous'); $p.BeginWaitForConnection($null, $null); Start-Sleep 60; $p.Dispose()
```

### Clic

Las pruebas automáticas cubren la acción, con sus argumentos y sin ella. Aquí se comprueba la ventana, que solo Windows puede traer al frente. Usa un agente simulado con `done` y mira otra aplicación mientras termina.

| Caso | Pasos | Resultado esperado | Criterios |
|---|---|---|---|
| En pantalla | Pulsa la notificación con Herdr detrás de otra ventana | Herdr pasa al frente y muestra la pestaña del agente | R5.1, R5.2, R5.3 |
| Centro de notificaciones | Espera a que se oculte, abre Win+N y púlsala con Herdr minimizado | Igual, y la ventana recupera su tamaño | R5.2, R5.3 |
| Maximizada y normal | Repite con Herdr en cada estado, minimizándolo antes | Vuelve al estado que tenía | R5.2 |
| Acción que falla | Cierra la pestaña del agente antes de pulsar | Herdr pasa al frente y no ocurre nada más | R5.5 |
| Descartar | Cierra la notificación con la X | No ocurre nada | R5.6 |

### Vida de la escucha

Las pruebas automáticas cubren el clic, la retirada del Centro de notificaciones, el vencimiento con un plazo corto y el cierre de una herdr-app simulada. Con la aplicación real, mira después de cada caso si queda alguna escucha:

```powershell
Get-CimInstance Win32_Process -Filter "Name='powershell.exe'" | Where-Object CommandLine -match 'toast\.ps1.* -Mode listen'
```

| Caso | Pasos | Resultado esperado | Criterios |
|---|---|---|---|
| Clic o descarte | Pulsa la única notificación pendiente, o quítala del Centro de notificaciones | La escucha termina en menos de 15 s | R5.1, R5.6 |
| Sigue pendiente | Deja una notificación en el Centro de notificaciones | La escucha sigue | R5.1 |
| Cierre de herdr-app | Cierra Herdr con una notificación pendiente | La notificación desaparece y la escucha termina | R5.6 |

Al terminar, vuelve a tu layout y borra la copia y la carpeta del mod.
