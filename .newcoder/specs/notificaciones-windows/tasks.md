---
status: approved
approved_by: Jose Manuel Aceituno
approved_at: 2026-12-27
approved_with: claude-code
spec: notificaciones-windows
owners: [Jose Manuel Aceituno]
---

# Tareas: notificaciones-windows

Decisión del 2026-12-27: herdr-app incluirá en su próxima versión la entrega por el sistema, también en Windows. Se termina solo una versión mínima para usarla mientras tanto: T4, T5, T7 y T8. T6, T9 y T10 quedan aplazadas.

- [x] **T1** Comprobar los cinco supuestos técnicos pendientes y fijar las alternativas de D1 y D4 · _R4.4, R5.1, R5.2_
    - [x] **T1.1** Crear un mod de prueba desechable, fuera de `mods/windows-toast/`, que cierre su overlay y siga en una tarea `cx.spawn(fn, { owner: null })`; comprobar que después puede llamar a `exec` y `notify`
    - [x] **T1.2** Comprobar que un proceso iniciado con `Start-Process`, oculto y sin redirecciones, sobrevive al final del `exec` que lo lanzó y no lo deja esperando
    - [x] **T1.3** Probar el clic con la ventana de herdr-app visible y minimizada, en pantalla y desde el Centro de notificaciones; normal y maximizada por separado quedan para T7.8
    - [x] **T1.4** Probar `herdr-app do <comando> '<json>'` con argumentos, usando `agent.focus` con `terminal`
    - [x] **T1.5** Comprobar que, con No molestar activo, Windows acepta la notificación sin emitir `Failed`
    - [x] **T1.6** Medir el retraso desde la emisión hasta que aparece la notificación con los dos procesos
    - [x] **T1.7** Anotar los resultados en `AGENTS.md` y retirar el mod de prueba
    - [x] **T1.8** Si falla la prueba 1 o la 2, parar y acordar con la persona la alternativa de D1 o D4, y actualizar el diseño antes de seguir
    - [x] **T1.9** Comprobar con un prototipo que una sola escucha atiende varias notificaciones por una canalización con nombre, y medir su memoria
- [x] **T2** Mostrar una notificación nativa con título y texto desde `toast.ps1` · _R1.4, R6.1, R6.2, R6.3, R7.1_ · depende de: T1
    - [x] **T2.1** Crear `mods/windows-toast/toast.ps1`, solo con ASCII, con los parámetros `-Mode launch|listen` y `-Payload`
    - [x] **T2.2** Decodificar la carga y leerla como JSON, sin evaluar nunca su contenido como código
    - [x] **T2.3** Crear `mods/windows-toast/ToastHost.cs` y compilarlo en cada ejecución con `CSharpCodeProvider` y los `.winmd` de Windows
    - [x] **T2.4** Construir la plantilla `ToastGeneric` con DOM: título y texto con `CreateTextNode`, y `<audio silent="true"/>` siempre
    - [x] **T2.5** Crear al arrancar la escucha la clave de `HKCU` con el AppUserModelID propio y el activador COM, borrarla al terminar, y fallar si no se puede crear o si `herdr-app.exe` no existe
    - [x] **T2.6** Consultar `Setting` antes de `Show`: ignorar `0x80070490` y tratar como fallo cualquier otro valor distinto de `Enabled`
    - [x] **T2.7** En modo `launch`, entregar la carga por la canalización con nombre, iniciando la escucha si no existe; la escucha responde `ok` tras 500 ms sin `Failed`
    - [x] **T2.8** Si vencen los 10 s, cancelar la notificación por la canalización antes de declarar el fallo
    - [x] **T2.9** Devolver los códigos 0, 1 y 2, y escribir el motivo en `stderr` sin título ni texto
    - [x] **T2.10** Garantizar una sola escucha con un mutex, también si dos lanzadores la inician a la vez, y limitar provisionalmente su vida
    - [x] **T2.11** Crear `tests/manual.md` con los casos desde la terminal: comillas, `<`, `>`, `&`, `$`, acentos graves, saltos de línea, emojis, ausencia de sonido y cada código de salida
- [x] **T3** Conectar el mod con el lanzador para entregar las notificaciones de herdr-app de principio a fin · _R1.1, R1.2, R1.3, R2.1, R2.2, R6.1, R7.2_ · depende de: T2
    - [x] **T3.1** Crear `mods/windows-toast/mod.json` con `{ "place": "none" }` y los campos que exige la guía
    - [x] **T3.2** Crear `mods/windows-toast/payload.js`, sin importar `herdr`, con `buildPayload` y `encodePayload` para título y texto
    - [x] **T3.3** Sanear los controles no válidos en XML 1.0, los sustitutos sueltos y `U+FFFE`/`U+FFFF`, conservando saltos de línea, tabuladores y emojis
    - [x] **T3.4** Recortar el título a 150 caracteres y el texto a 900 con `…`, sin partir emojis
    - [x] **T3.5** Codificar con `encodeURIComponent` y escapar también la comilla simple, que esa función deja sin codificar
    - [x] **T3.6** Lanzar un error si no queda contenido o si la carga codificada supera 24 000 caracteres
    - [x] **T3.7** Crear `mods/windows-toast/main.js`: la copia de aviso deja `props()` en la cola y se cierra; la copia fija ejecuta el lanzador con `timeout: 20000`; sin copia fija, la de aviso hace la entrega
    - [x] **T3.8** Evitar todo efecto secundario con `checking()`, y no llamar a `playSound` ni cambiar `settings.json`
    - [x] **T3.9** Registrar los fallos con `console.log`, sin título ni texto; la recuperación llega en la tarea 5
    - [x] **T3.10** Escribir `tests/payload.test.mjs` para saneado, recorte, codificación, contenido vacío y carga excesiva
    - [x] **T3.11** Pasar `node --test tests/payload.test.mjs` y `herdr-app check mods/windows-toast`
    - [x] **T3.12** Añadir a `tests/manual.md` y ejecutar los casos de agente que necesita a la persona, agente terminado, `notify()` de otro mod, y layout con la clave `toast` y sin ella, con el bloque flotante y sin él
- [x] **T4** Reproducir el aviso interno dentro del mod · _R4.2_ · depende de: T3
    - [x] **T4.1** Crear `mods/windows-toast/internal-toast.js` a partir del mod de serie `mods/toast/`, indicando la versión de herdr-app de la que procede
    - [x] **T4.2** Conservar título, texto, nivel, icono, acción, `timeout` y `fitHeight`, además del caso `needs login` con su botón de copiar
    - [x] **T4.3** Dibujarlo desde `main.js` cuando `platform` no sea `windows`
    - [x] **T4.4** Pasar `herdr-app check mods/windows-toast`
    - [x] **T4.5** Añadir a `tests/manual.md` la comparación con el aviso de serie: aspecto, clic, caducidad y `needs login`, con una forma temporal de forzar esta vía que no quede en el código
- [x] **T5** Recuperar con el aviso interno las notificaciones que Windows no pueda mostrar · _R4.1, R4.2, R4.3, R6.4_ · depende de: T4
    - [x] **T5.1** Añadir a `payload.js` las funciones `signature`, `markInternal` y `takeInternal`, con el contador `internalOnce` a nivel de módulo
    - [x] **T5.2** Llevar a un único punto de recuperación los errores de `buildPayload`, el rechazo de `exec` y cualquier código distinto de 0
    - [x] **T5.3** En ese punto, marcar la notificación y volver a publicarla con `notify()` y los datos originales, omitiendo los campos ausentes
    - [x] **T5.4** Consumir la marca en `init()` y dibujar el aviso interno sin volver a lanzar Windows; al cerrarse la copia fija, volver a publicar lo que quede en la cola
    - [x] **T5.5** Ampliar `tests/payload.test.mjs`: firma estable tras volver a publicar, marca consumida una sola vez y dos notificaciones idénticas
    - [x] **T5.6** Añadir a `tests/manual.md` y ejecutar los fallos provocados: notificaciones de Herdr desactivadas en Windows, script ausente, error de compilación, escucha sin respuesta y texto sin caracteres admitidos
    - [x] **T5.7** Comprobar que cada fallo muestra un solo aviso interno, sin bucle, y que cada éxito no muestra ninguno
- [ ] **T6** Aplicar nivel, icono y duración a la notificación de Windows · _R3.1, R3.2, R3.3, R3.4, R3.5_ · depende de: T5
    - [ ] **T6.1** Normalizar el nivel en `payload.js` a `Info`, `Success`, `Warning` o `Error`, y omitirlo si falta o es desconocido
    - [ ] **T6.2** Calcular la duración: `long` si `timeout` supera 7000 ms y `short` en los demás casos
    - [ ] **T6.3** Resolver el icono respecto a `appHome()` o como ruta absoluta; aceptar PNG, JPG y GIF locales, y omitir URL, rutas UNC, SVG y otros formatos
    - [ ] **T6.4** Omitir en la escucha el icono cuyo archivo no exista, sin que falle la notificación
    - [ ] **T6.5** Añadir en `ToastHost.cs` el texto de atribución, `duration` y el icono como `appLogoOverride`, usando `SetAttribute` para los atributos
    - [ ] **T6.6** Ampliar `tests/payload.test.mjs` con cada nivel, los límites del `timeout`, los tipos de icono y los campos ausentes
    - [ ] **T6.7** Añadir a `tests/manual.md` y ejecutar los casos visuales: cada nivel, icono PNG, icono SVG, icono inexistente y notificación solo con título
- [x] **T7** Pasar herdr-app al frente y ejecutar la acción al hacer clic · _R5.1, R5.2, R5.3, R5.4, R5.5, R5.6_ · depende de: T5
    - [x] **T7.1** Incluir `action` en la carga con `name` y `args`, y omitirla si no existe
    - [x] **T7.2** Atender `Activate` del activador COM en `ToastHost.cs`, buscando la acción por el identificador de `launch` e ignorando el evento `Activated`: localizar la ventana de herdr-app, restaurarla si está minimizada y pasarla al frente antes de ejecutar la acción
    - [x] **T7.3** Ejecutar `herdr-app.exe do <name> <json>` con `ProcessStartInfo`, sin shell y con las comillas escapadas según las reglas de Windows; omitir el JSON si no hay argumentos
    - [x] **T7.4** Registrar el fallo de la acción sin que afecte al foco
    - [x] **T7.5** Dejar de esperar el clic, sin ejecutar la acción, cuando llegue `Dismissed` con `UserCanceled` o `ApplicationHidden`
    - [x] **T7.6** Ampliar `tests/payload.test.mjs` con acción con argumentos, sin argumentos y ausente
    - [x] **T7.7** Probar el escapado con argumentos que contengan comillas, barras invertidas y espacios
    - [x] **T7.8** Añadir a `tests/manual.md` y ejecutar: clic que abre el agente emisor, clic sin acción, acción que falla, descarte sin clic, y ventana normal, minimizada y maximizada
- [ ] **T8** Controlar la vida del proceso de escucha y la caducidad de la notificación · _R5.1, R5.6_ · depende de: T7
    - [ ] **T8.1** Sustituir el límite provisional por 30 minutos por notificación, con su `ExpirationTime`, y terminar la escucha cuando no quede ninguna pendiente
    - [ ] **T8.2** Seguir esperando tras `Dismissed: TimedOut`, para atender el clic desde el Centro de notificaciones
    - [ ] **T8.3** Retirar cada notificación al vencer su plazo, y todas al cerrarse herdr-app
    - [ ] **T8.4** Añadir a `tests/manual.md` y ejecutar: clic desde el Centro de notificaciones, cierre de herdr-app y vencimiento con un plazo acortado solo para la prueba
    - [ ] **T8.5** Comprobar que no quedan procesos `powershell.exe` tras hacer clic, descartar, cerrar herdr-app o vencer el plazo
- [ ] **T9** Validar el conjunto en la aplicación con el guion manual completo · _R1.1, R1.2, R1.3, R4.1, R4.3, R4.4, R6.1, R6.2, R6.3, R7.1, R7.2_ · depende de: T8
    - [ ] **T9.1** Revisar `tests/manual.md` para que cada criterio que no cubren las pruebas automáticas tenga pasos y resultado esperado
    - [ ] **T9.2** Comprobar que con No molestar activo no aparece el aviso interno
    - [ ] **T9.3** Enviar textos que intenten inyectar código, marcado o argumentos, y comprobar que se muestran literalmente
    - [ ] **T9.4** Enviar ráfagas y notificaciones idénticas, y comprobar que no hay pérdidas ni duplicados
    - [ ] **T9.5** Comprobar que solo suenan los sonidos de herdr-app
    - [ ] **T9.6** Medir la memoria de la escucha con 20 notificaciones pendientes
    - [ ] **T9.7** Ajustar el margen de 500 ms si alguna prueba detecta un `Failed` tardío
    - [ ] **T9.8** Ejecutar `herdr-app check mods/windows-toast` y `node --test tests/payload.test.mjs`
    - [ ] **T9.9** Anotar en `tests/manual.md` los resultados y las versiones de Windows y herdr-app, y corregir los fallos encontrados
- [ ] **T10** Preparar la publicación del mod en herdr.dev/mods · _transversal_ · depende de: T9
    - [ ] **T10.1** Escribir `RECIPE.md` en la raíz con las secciones que pide la guía de herdr-app, y `README.md` con requisitos, instalación, clave `toast` y bloque flotante en un layout personal, y desinstalación
    - [ ] **T10.2** Avisar en ambos de que el mod ejecuta PowerShell, compila C# en local y lee iconos de fuera de su carpeta
    - [ ] **T10.3** Documentar las limitaciones: iconos SVG omitidos, caducidad a los 30 minutos, varias ventanas o instancias, y ruta de instalación esperada
    - [ ] **T10.4** Crear `preview.png` en la raíz con una notificación de ejemplo sin datos privados
    - [ ] **T10.5** Seguir el README desde una instalación limpia y comprobar que el mod funciona, y que al desinstalarlo vuelve el aviso de serie
    - [ ] **T10.6** Actualizar `AGENTS.md` con los comandos de prueba y los hechos comprobados
    - [ ] **T10.7** Pedir confirmación a la persona antes de añadir el topic `herdr-mod` al repositorio, que ya es público
