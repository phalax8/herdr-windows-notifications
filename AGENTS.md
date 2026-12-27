# AGENTS.md — herdr-windows-notification

## Qué es

Mod para herdr-app (la aplicación de escritorio, no la CLI `herdr`) que muestra sus notificaciones como notificaciones nativas de Windows. El mod se llama `windows-toast` y vive en `mods/windows-toast/`.

## herdr-app

- La guía y los tipos están en `~/.config/herdr-app/`: `AGENTS.md`, `herdr.d.ts` y `gpui-kit.d.ts`. El aviso interno es el mod de serie `mods/toast/`.
- Un mod es una carpeta con `mod.json` y `main.js`. Es JavaScript sobre gpui-kit: no hay DOM, API de Node ni `setTimeout`.
- `"toast": "windows-toast"` en la raíz de un layout personal activa el mod. Recibe `props()` con `{title, body, level, icon, action, timeout, overlay}` y se cierra con `closeOverlay(props().overlay)`.
- `exec()` tiene un límite de 30 s por defecto y de 10 minutos como máximo.

## Notificaciones de Windows

Comprobado el 2026-12-27 con una prueba en Windows 11 y herdr-app 0.1.21:

- Las API WinRT se usan desde `powershell.exe` 5.1.
- El AppUserModelID de herdr-app es la ruta de su ejecutable, `%LOCALAPPDATA%\Programs\herdr-app\herdr-app.exe`. Con él, Windows acepta la notificación sin registrar nada.
- Leer `ToastNotifier.Setting` antes de la primera notificación falla con 0x80070490, aunque `Show` funciona. No es un fallo de entrega.
- `Add-Type` no puede referenciar los `.winmd`. `CSharpCodeProvider` sí, y compila en unos 0,2 s.
- El título y el texto se añaden con `CreateTextNode`, nunca concatenados en el XML.
- Mientras el proceso que envió la notificación sigue vivo, recibe el evento `Activated`. Desde él, `SetForegroundWindow` trajo Herdr al frente y `herdr-app do agent.focus --terminal <id>` respondió `ok`.

Sin comprobar: qué ocurre al pulsar la notificación cuando ese proceso ya ha terminado, si el proceso sobrevive al cierre del mod, y el clic con la ventana minimizada.

## Publicación

El mod se publica en herdr.dev/mods con el topic `herdr-mod` en el repositorio de GitHub. Necesita `mods/windows-toast/`, `RECIPE.md` y `preview.png` en la raíz. El formato de `RECIPE.md` está en la guía de herdr-app.

## Comprobaciones

- `herdr-app check mods/windows-toast` tras cada cambio. No prueba los estados asíncronos: pruébalo también en la aplicación.

## Worktrees y trabajo en paralelo

- Implementa cada tarea de una spec en su propio worktree y su propia rama, salvo que ya estés en uno o la persona pida trabajar en su copia.
- Paraleliza solo si la persona lo pide, y solo lo que `newcoder spec plan` da como paralelizable.
- Integra las ramas de una en una, con los tests después de cada una. Ante un conflicto o un fallo, para y pregunta.
- El procedimiento completo está en la skill `newcoder-parallel`.
