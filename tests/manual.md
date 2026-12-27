# Pruebas manuales

Lo que las pruebas automáticas no pueden ver. Antes de empezar, pasa las automáticas desde la raíz del repositorio:

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File tests/toast.tests.ps1
```

Muestran tres notificaciones y tardan menos de un minuto. Si hay una escucha en marcha, terminan con código 3: espera a que acabe.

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
