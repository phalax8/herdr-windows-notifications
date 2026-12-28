# windows-toast

Mod para [herdr-app](https://github.com/herdrdev/herdr-app) que muestra sus notificaciones como notificaciones nativas de Windows.

> **Solución provisional.** herdr-app ya tiene en su rama `master` un ajuste propio para esto, `"notifications": "system"` (Settings › Alerts), que no está en la 0.1.21. Si tu versión lo incluye, úsalo en lugar de este mod.

## Qué hace

- Muestra en Windows el título y el texto de cada notificación de herdr-app.
- Al pulsarla, pasa Herdr al frente y abre el agente que avisó. También funciona desde el Centro de notificaciones, durante 30 minutos.
- Si Windows no puede mostrarla, por ejemplo porque has desactivado las notificaciones de «Herdr», aparece dentro de Herdr.
- No añade sonidos: solo suenan los de herdr-app.

No muestra el icono ni el nivel de la notificación.

## Requisitos

Windows con Windows PowerShell 5.1, que ya viene incluido. Está probado en Windows 11 con herdr-app 0.1.21 instalada en su ruta habitual, `%LOCALAPPDATA%\Programs\herdr-app`.

## Qué ejecuta en tu equipo

- Lanza `powershell.exe` con `-ExecutionPolicy Bypass` y compila en local `ToastHost.cs`.
- Mantiene un proceso oculto de unos 90 MB mientras haya notificaciones que se puedan pulsar. Termina solo, también al cerrar Herdr.
- Mientras ese proceso está abierto, crea la clave `HKCU\Software\Classes\AppUserModelId\Herdr.WindowsToast`. No necesita permisos de administrador.

## Instalación

1. En PowerShell, desde la raíz de este repositorio, copia el mod:

   ```powershell
   New-Item -ItemType Directory -Force "$HOME\.config\herdr-app\mods" | Out-Null
   Copy-Item -Recurse -Force mods\windows-toast "$HOME\.config\herdr-app\mods\"
   ```

2. Haz una copia de tu layout. Cambia `main` por el nombre del que uses:

   ```powershell
   herdr-app do layout.clone --name main --as main-windows-toast
   ```

3. Abre `~\.config\herdr-app\layouts\main-windows-toast.json` y añade en la raíz la clave `toast` y el bloque de `floating`. Si ya tienes `floating`, conserva sus bloques y añade este:

   ```json
   "toast": "windows-toast",
   "floating": [
     { "id": "windows-toast", "content": { "mod": "windows-toast" }, "edge": "bottom", "align": "end" }
   ]
   ```

herdr-app cambia a la copia al crearla. Si no está activa, usa `herdr-app do layout.switch --name main-windows-toast`.

## Desinstalación

Vuelve a tu layout con `herdr-app do layout.switch --name main`. Después borra `layouts\main-windows-toast.json` y la carpeta `mods\windows-toast`, ambos dentro de `~\.config\herdr-app`.

## Desarrollo

Las pruebas automáticas y el guion manual están en `tests/`. `AGENTS.md` recoge cómo ejecutarlas y lo que se ha comprobado sobre herdr-app y Windows.

## Licencia

MIT, en `LICENSE`. El aviso interno adapta el de herdr-app, con licencia Apache 2.0, en `mods/windows-toast/LICENSE-APACHE`.
