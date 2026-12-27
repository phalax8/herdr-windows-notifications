---
status: approved
approved_by: Jose Manuel Aceituno
approved_at: 2026-12-27
approved_with: claude-code
owners: [Jose Manuel Aceituno]
---

# Requisitos: notificaciones-windows

## R1. Mostrar las notificaciones de herdr-app como notificaciones nativas de Windows

**Historia:** Como persona que usa herdr-app en Windows, quiero recibir todas sus notificaciones como notificaciones nativas del sistema, para enterarme de ellas aunque no esté mirando la ventana de la aplicación.

- **R1.1** CUANDO herdr-app emite una notificación porque un agente necesita a la persona, EL SISTEMA DEBE mostrar una notificación nativa de Windows.
- **R1.2** CUANDO herdr-app emite una notificación porque un agente ha terminado, EL SISTEMA DEBE mostrar una notificación nativa de Windows.
- **R1.3** CUANDO otro mod envía una notificación con notify(), EL SISTEMA DEBE mostrar una notificación nativa de Windows.
- **R1.4** CUANDO el sistema muestra una notificación de Windows, EL SISTEMA DEBE incluir en ella el título y el texto recibidos.

## R2. Activar el mod con la clave toast del layout

**Historia:** Como persona que configura herdr-app, quiero activar las notificaciones de Windows con la clave toast del layout, para decidir si sustituyen al aviso interno.

- **R2.1** DONDE la clave toast del layout selecciona este mod, EL SISTEMA DEBE gestionar con él las notificaciones de herdr-app.
- **R2.2** DONDE la clave toast del layout no selecciona este mod, EL SISTEMA NO DEBE mostrar notificaciones de Windows.

## R3. Aplicar nivel, icono y timeout

**Historia:** Como persona que usa herdr-app, quiero que la notificación de Windows respete el nivel, el icono y el timeout recibidos, para reconocer su importancia y que permanezca visible el tiempo adecuado.

- **R3.1** CUANDO el sistema recibe una notificación con nivel, EL SISTEMA DEBE reflejar ese nivel en la notificación de Windows.
- **R3.2** CUANDO el sistema recibe una notificación con icono, EL SISTEMA DEBE representar ese icono en la notificación de Windows.
- **R3.3** CUANDO el sistema recibe una notificación con timeout, EL SISTEMA DEBE aplicar a la notificación de Windows la duración admitida por Windows que corresponda a ese timeout.
- **R3.4** SI el icono recibido no se puede representar en Windows, ENTONCES EL SISTEMA DEBE mostrar la notificación de Windows sin ese icono.
- **R3.5** SI una notificación llega sin nivel, icono, acción o timeout, ENTONCES EL SISTEMA DEBE mostrar la notificación de Windows con los datos disponibles.

## R4. Sustituir el aviso interno sin perder notificaciones

**Historia:** Como persona que usa herdr-app, quiero ver cada notificación por una sola vía y que siempre haya una alternativa si Windows falla, para no recibir duplicados ni perder avisos.

- **R4.1** CUANDO Windows muestra una notificación, EL SISTEMA NO DEBE mostrar el aviso interno de esa misma notificación.
- **R4.2** SI Windows no puede mostrar una notificación, ENTONCES EL SISTEMA DEBE mostrar el aviso interno con el título, el texto, el nivel, el icono, la acción y el timeout recibidos.
- **R4.3** SI falla el intento de mostrar una notificación en Windows, ENTONCES EL SISTEMA NO DEBE descartar esa notificación sin mostrar el aviso interno.
- **R4.4** SI Windows acepta una notificación pero no la muestra en pantalla porque está activo el modo No molestar, ENTONCES EL SISTEMA NO DEBE mostrar el aviso interno.

## R5. Ejecutar la acción al hacer clic

**Historia:** Como persona que usa herdr-app, quiero hacer clic en la notificación de Windows para ejecutar su acción y volver a la aplicación, para atender enseguida al agente que la envió. (Viabilidad pendiente de una prueba técnica.)

- **R5.1** CUANDO la persona hace clic en una notificación de Windows que tiene acción, EL SISTEMA DEBE ejecutar la acción de esa notificación.
- **R5.2** CUANDO la persona hace clic en una notificación de Windows, EL SISTEMA DEBE pasar al frente la ventana de herdr-app.
- **R5.3** CUANDO la persona hace clic en una notificación de Windows cuya acción es ir a un agente, EL SISTEMA DEBE mostrar en herdr-app el agente que la envió.
- **R5.4** SI la notificación de Windows no tiene acción, ENTONCES EL SISTEMA NO DEBE ejecutar ninguna acción al hacer clic en ella.
- **R5.5** SI la acción falla al ejecutarse, ENTONCES EL SISTEMA DEBE pasar igualmente al frente la ventana de herdr-app.
- **R5.6** EL SISTEMA NO DEBE ejecutar la acción de una notificación en la que la persona no ha hecho clic.

## R6. Tratar el título y el texto siempre como texto literal

**Historia:** Como persona que usa herdr-app, quiero que el contenido de las notificaciones se muestre tal cual y nunca se interprete, para que ningún agente o mod pueda ejecutar código ni alterar la notificación a través de su texto.

- **R6.1** CUANDO el título o el texto contienen caracteres especiales, como comillas, `<`, `>`, `&`, `$`, acentos graves, saltos de línea o emojis, EL SISTEMA DEBE entregarlos a Windows como texto literal.
- **R6.2** EL SISTEMA NO DEBE ejecutar como código ningún fragmento del título ni del texto.
- **R6.3** EL SISTEMA NO DEBE interpretar como marcado ningún fragmento del título ni del texto.
- **R6.4** SI el título o el texto contienen caracteres que Windows no admite en una notificación, ENTONCES EL SISTEMA DEBE mostrar el resto del contenido o recurrir al aviso interno.

## R7. Dejar los sonidos en manos de herdr-app

**Historia:** Como persona que usa herdr-app, quiero que los sonidos los siga gestionando la aplicación, para no oír sonidos duplicados.

- **R7.1** CUANDO el sistema muestra una notificación de Windows, EL SISTEMA DEBE mostrarla sin sonido propio.
- **R7.2** EL SISTEMA NO DEBE modificar la gestión de sonidos de herdr-app.

## Fuera de alcance

- Notificaciones nativas en macOS y Linux.
- Notificaciones de la CLI `herdr`.
