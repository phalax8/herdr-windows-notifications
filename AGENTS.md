# AGENTS.md — herdr-windows-notification

## Qué es

Mod para herdr-app (la aplicación de escritorio, no la CLI `herdr`) que muestra sus notificaciones como notificaciones nativas de Windows. El mod se llama `windows-toast` y vive en `mods/windows-toast/`.

## Alcance

herdr-app tendrá en su próxima versión un ajuste propio, `"notifications": "system"` (Settings › Alerts), que muestra las notificaciones en Windows. Está en su `master` desde el 2026-12-11 y no en la 0.1.21. Con él activo, herdr-app no abre el mod de avisos. Por eso aquí solo se termina una versión mínima (T4, T5, T7 y T8), que no se publica en la galería. Quedó terminada el 2026-12-28. T6, T9 y T10 están aplazadas: no las retomes sin que la persona lo pida.

## herdr-app

- La guía y los tipos están en `~/.config/herdr-app/`: `AGENTS.md`, `herdr.d.ts` y `gpui-kit.d.ts`. El aviso interno es el mod de serie `mods/toast/`.
- Un mod es una carpeta con `mod.json` y `main.js`. Es JavaScript sobre gpui-kit: no hay DOM, API de Node ni `setTimeout`.
- `"toast": "windows-toast"` en la raíz de un layout personal activa el mod. Recibe `props()` con `{title, body, level, icon, action, timeout, overlay}` y se cierra con `closeOverlay(props().overlay)`.
- `exec()` tiene un límite de 30 s por defecto y de 10 minutos como máximo.

## Notificaciones de Windows

Comprobado el 2026-12-27 con una prueba en Windows 11 y herdr-app 0.1.21:

- Las API WinRT se usan desde `powershell.exe` 5.1.
- El AppUserModelID de herdr-app es la ruta de su ejecutable, `%LOCALAPPDATA%\Programs\herdr-app\herdr-app.exe`. Con él, Windows acepta la notificación sin registrar nada, pero los clics del Centro de notificaciones no llegan. El mod usa un id propio con activador COM (más abajo).
- Leer `ToastNotifier.Setting` antes de la primera notificación falla con 0x80070490, aunque `Show` funciona. No es un fallo de entrega.
- `Add-Type` no puede referenciar los `.winmd`. `CSharpCodeProvider` sí, y compila en unos 0,2 s.
- El título y el texto se añaden con `CreateTextNode`, nunca concatenados en el XML.
- Con la notificación en pantalla y el proceso que la envió vivo, llega el evento `Activated`; desde el Centro de notificaciones, no. No basta para atender los clics. Desde él, `SetForegroundWindow` trajo Herdr al frente y `herdr-app do agent.focus --terminal <id>` respondió `ok`.

Comprobado en T1:

- `cx.spawn(fn, { owner: null })` no sobrevive al cierre de su copia: empieza, pero no continúa tras el siguiente `await`, aunque quede otra copia abierta. No depende de cuándo se cierre.
- Si el aviso sigue abierto mientras espera a `exec`, herdr-app dibuja un recuadro vacío durante unos 0,8 s. `"overlay": { "frame": "none" }` en `mod.json` no lo quita en los avisos.
- Una copia fija del mod en `floating` puede hacer el trabajo: el aviso deja los datos en una cola a nivel de módulo y se cierra en `init()`. La copia fija ocupa 0 × 0 y no se ve ningún recuadro.
- Lo que se ejecuta dentro de la llamada de una copia pertenece a esa copia, aunque sea la continuación de una tarea de otra. Si un aviso despierta a la copia fija resolviendo una promesa, las tareas que esta lance se cortan al cerrarse el aviso: el `exec` ya iniciado sigue, pero su resultado se pierde. Por eso la copia fija consulta la cola con `cx.sleep`.
- Cambiar cualquier fichero del mod lo recarga. Durante unos segundos la copia fija y los avisos pueden no compartir el estado de módulo. Al instalarlo ocurre una vez, porque herdr-app escribe `gpui-kit.d.ts` y `jsconfig.json`.
- Un proceso iniciado con `Start-Process -WindowStyle Hidden` sin redirecciones sobrevive al `exec` que lo lanzó y no lo deja esperando.
- Desde el `exec` hasta que Windows acepta la notificación pasan entre 0,7 y 1 s. Cada proceso de escucha ocupa unos 90 MB.
- Una sola escucha atiende varias notificaciones por una canalización con nombre: 20 pendientes ocupan 86 MB en total. Con tres lanzadores a la vez, el mutex deja una sola. La respuesta tarda 1,5 s en frío y 0,6 s en caliente, con los 500 ms de margen para `Failed` incluidos. Con el equipo cargado, en frío se han medido entre 4 y 9,5 s.
- La escucha necesita `powershell.exe -MTA`. En STA, `Show` desde otro subproceso falla con `RPC_E_WRONG_THREAD` (0x8001010E).
- Con No molestar activo, Windows acepta la notificación sin emitir `Failed` y envía `Dismissed: TimedOut` al instante. Queda en el Centro de notificaciones.
- El evento `Activated` del objeto no llega si se pulsa la notificación en el Centro de notificaciones, aunque el proceso siga vivo. Un activador COM sí lo recibe: `CustomActivator` en `HKCU\Software\Classes\AppUserModelId\<id propio>`, más la clase registrada en el proceso con `RegisterTypeForComClients`. No hace falta `LocalServer32` ni administrador, y la clave puede borrarse al terminar.
- Al recibir `Dismissed: UserCanceled` la notificación puede seguir en el Centro de notificaciones: `History` la mostraba más de tres segundos después. Por eso el mod solo la olvida cuando falta en `History`.
- Con el activador COM, un mismo clic llega dos veces: a `Activate` y al evento `Activated`. Solo hay que atender el primero.
- Desde `Activate`, con la ventana minimizada, `ShowWindow(SW_RESTORE)` y `SetForegroundWindow` la traen al frente, y `herdr-app do agent.focus '{"terminal":"<id>"}'` abre el terminal. Si el terminal no existe, termina con código 1 y un error en JSON.

## Publicación (aplazada, ver «Alcance»)

Si se retoma, el mod se publica en herdr.dev/mods con el topic `herdr-mod` en el repositorio de GitHub. Necesita `mods/windows-toast/`, `RECIPE.md` y `preview.png` en la raíz. El formato de `RECIPE.md` está en la guía de herdr-app.

## Comprobaciones

- `powershell.exe -NoProfile -ExecutionPolicy Bypass -File tests/toast.tests.ps1` tras cambiar `toast.ps1` o `ToastHost.cs`. Muestra varias notificaciones reales.
- `node --test tests/payload.test.mjs` tras cambiar `payload.js`.
- `tests/manual.md` explica cómo probar el mod en herdr-app. `tests/fake-agent.mjs` simula un agente que termina o que necesita a la persona.
- Los `.ps1` solo llevan ASCII.
- `herdr-app check mods/windows-toast` tras cada cambio. No prueba los estados asíncronos: pruébalo también en la aplicación.

## Worktrees y trabajo en paralelo

- Implementa cada tarea de una spec en su propio worktree y su propia rama, salvo que ya estés en uno o la persona pida trabajar en su copia.
- Paraleliza solo si la persona lo pide, y solo lo que `newcoder spec plan` da como paralelizable.
- Integra las ramas de una en una, con los tests después de cada una. Ante un conflicto o un fallo, para y pregunta.
- El procedimiento completo está en la skill `newcoder-parallel`.
