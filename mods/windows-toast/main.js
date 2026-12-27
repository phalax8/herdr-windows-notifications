// Muestra las notificaciones de herdr-app como notificaciones de Windows.
//
// El mod se abre de dos formas:
// - Copia de aviso: herdr-app abre una por notificación. Deja los datos en la cola y se cierra.
// - Copia fija: el bloque flotante del layout. No se ve, y entrega lo que llega a la cola.
// Hacen falta las dos porque las tareas de una copia se cortan al cerrarla, y un aviso
// que sigue abierto muestra un recuadro vacío.
import { View, div } from "gpui-kit";
import { appHome, checking, closeOverlay, exec, notify, props, window } from "herdr";
import { internalToast } from "./internal-toast.js";
import { buildPayload, encodePayload, markInternal, takeInternal } from "./payload.js";

// El código de módulo se comparte entre copias.
const queue = [];
let pinned = null;
const QUEUE_CHECK_MS = 100;

async function deliver(notification) {
  try {
    const payload = encodePayload(buildPayload(notification));
    const script = `${appHome()}/mods/windows-toast/toast.ps1`;
    const args = ["-NoProfile", "-NonInteractive", "-ExecutionPolicy", "Bypass", "-File", script];
    const result = await exec("powershell.exe", [...args, "-Mode", "launch", "-Payload", payload], { timeout: 20000 });
    if (result.code !== 0) throw new Error(`exit code ${result.code}: ${result.stderr.trim()}`);
  } catch (error) {
    // Sin el título ni el texto de la notificación.
    console.log(`windows-toast: not delivered: ${error?.message ?? error}`);
    showInternal(notification);
  }
}

// La publica otra vez, marcada: la copia que la reciba dibuja el aviso interno.
function showInternal({ title, body, level, icon, action, timeout }) {
  const fields = { title: title ?? "", body, level, icon, action, timeout };
  const notification = Object.fromEntries(Object.entries(fields).filter(([, value]) => value != null));
  markInternal(notification);
  notify(notification);
}

// window() es null mientras no hay ventana; el mod solo se instala en Windows.
function onWindows() {
  return (window()?.platform ?? "windows") === "windows";
}

export default class WindowsToast extends View {
  init(_props, cx) {
    if (checking()) return;
    const received = { ...(props() ?? {}) };
    if (received.float) this.pin(cx);
    else if (takeInternal(received) || !onWindows()) this.internal = true;
    else this.receive(received, cx);
  }

  pin(cx) {
    pinned = this;
    cx.spawn(async (cx) => {
      // Consulta la cola en lugar de esperar a que el aviso la despierte: lo que se reanuda
      // dentro de la llamada de otra copia pertenece a ella, y se corta cuando se cierra.
      for (;;) {
        await cx.sleep(QUEUE_CHECK_MS);
        // Cada entrega en su tarea: una lenta no retrasa a las demás.
        while (queue.length) {
          const next = queue.shift();
          cx.spawn(() => deliver(next));
        }
      }
    });
  }

  receive({ overlay, ...notification }, cx) {
    if (pinned) {
      queue.push(notification);
      closeOverlay(overlay);
      return;
    }
    // Sin copia fija, este aviso sigue abierto hasta que Windows responde.
    cx.spawn(async () => {
      await deliver(notification);
      closeOverlay(overlay);
    });
  }

  async close() {
    if (pinned !== this) return;
    pinned = null;
    // Nadie más va a entregar lo que queda.
    for (const notification of queue.splice(0)) showInternal(notification);
  }

  render() {
    return this.internal ? internalToast(this, props() ?? {}) : div();
  }
}
