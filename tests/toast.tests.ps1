# Tests toast.ps1 against Windows itself: sends notifications and reads them back.
# Run: powershell.exe -NoProfile -ExecutionPolicy Bypass -File tests/toast.tests.ps1
$ErrorActionPreference = 'Stop'
$script = (Resolve-Path "$PSScriptRoot\..\mods\windows-toast\toast.ps1").Path
$appId = 'Herdr.WindowsToast'
$key = "HKCU:\Software\Classes\AppUserModelId\$appId"
$session = [Diagnostics.Process]::GetCurrentProcess().SessionId
$pipeName = "herdr-windows-toast-$session"
$shell = "$env:WINDIR\System32\WindowsPowerShell\v1.0\powershell.exe"
$script:failures = 0
[void][Windows.UI.Notifications.ToastNotificationManager, Windows.UI.Notifications, ContentType = WindowsRuntime]

function Check([string]$Name, [bool]$Ok, [string]$Detail = '') {
    if ($Ok) { "ok   $Name" } else { $script:failures++; "FAIL $Name $Detail" }
}
function Encode($Value) { [Uri]::EscapeDataString((ConvertTo-Json $Value -Compress)) }
function Start-Mode([string]$Arguments) {
    $p = Start-Process $shell -ArgumentList "-MTA -NoProfile -NonInteractive -ExecutionPolicy Bypass -File `"$script`" $Arguments" -WindowStyle Hidden -PassThru
    [void]$p.Handle; $p
}
function Send([string]$Payload) { $p = Start-Mode "-Mode launch -Payload $Payload"; if (-not $p.WaitForExit(20000)) { $p.Kill(); return 'hung' }; $p.ExitCode }
function Start-Listener([int]$Life) {
    $p = Start-Mode "-Mode listen -LifeSeconds $Life -Herdr `"$fakeHerdr`""
    for ($i = 0; $i -lt 100 -and -not ([IO.Directory]::GetFiles('\\.\pipe\') -like "*\$pipeName"); $i++) { Start-Sleep -Milliseconds 100 }
    $p
}
function Get-Shown { @([Windows.UI.Notifications.ToastNotificationManager]::History.GetHistory($appId)) }
function Get-Texts($Toast) { @($Toast.Content.GetElementsByTagName('text') | ForEach-Object { $_.InnerText }) }

# Clicks through the COM activator, the way Windows does.
Add-Type -TypeDefinition @'
using System; using System.Runtime.InteropServices;
[ComImport, Guid("53E31837-6600-4A81-9395-75CFFE746F94"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
public interface IActivation { void Activate([MarshalAs(UnmanagedType.LPWStr)] string app, [MarshalAs(UnmanagedType.LPWStr)] string args, IntPtr data, uint count); }
public static class Click {
  [DllImport("ole32.dll", PreserveSig = false)] static extern void CoCreateInstance([MarshalAs(UnmanagedType.LPStruct)] Guid id, IntPtr outer, uint context, [MarshalAs(UnmanagedType.LPStruct)] Guid iid, [MarshalAs(UnmanagedType.Interface)] out IActivation found);
  public static void Send(string clsid, string args) { IActivation a; CoCreateInstance(new Guid(clsid), IntPtr.Zero, 4, typeof(IActivation).GUID, out a); a.Activate("Herdr.WindowsToast", args, IntPtr.Zero, 0); Marshal.ReleaseComObject(a); }
}
'@
function Send-Click($Toast) { [Click]::Send((Get-ItemProperty $key).CustomActivator, $Toast.Content.DocumentElement.GetAttribute('launch')) }
# Stands in for herdr-app: writes down its arguments, one per line, and fails when told to.
$app = $null; $listener = $null
$work = Join-Path ([IO.Path]::GetTempPath()) "windows-toast-tests-$PID"
[void](New-Item -ItemType Directory $work)
try {
$fakeHerdr = "$work\fake-herdr.exe"
Add-Type -OutputType ConsoleApplication -OutputAssembly $fakeHerdr -TypeDefinition @'
using System; using System.IO; using System.Text;
static class P { static int Main(string[] a) {
  if (a[0] == "wait") { System.Threading.Thread.Sleep(300000); return 0; }
  File.WriteAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, Guid.NewGuid() + ".log"), string.Join("\n", a), new UTF8Encoding(false));
  return a.Length > 1 && a[1] == "fails" ? 1 : 0; } }
'@
function Get-Calls { @(Get-ChildItem "$work\*.log" | ForEach-Object { [IO.File]::ReadAllText($_.FullName) }) }
# Waits for that many calls, and a little more in case there is one too many.
function Wait-Calls([int]$Count) { for ($i = 0; $i -lt 50 -and @(Get-Calls).Count -lt $Count; $i++) { Start-Sleep -Milliseconds 100 }; Start-Sleep -Milliseconds 500 }
function Wait-End($Process, [int]$Seconds) { [void]$Process.WaitForExit($Seconds * 1000); $Process.HasExited -and -not (Test-Path $key) }
$mutex = New-Object Threading.Mutex($false, "Local\$pipeName")
if (-not $mutex.WaitOne(0)) { 'A listener is running: wait for it to end and try again.'; exit 3 }
# The listener lives only while "herdr-app" runs.
$app = Start-Process $fakeHerdr -ArgumentList 'wait' -WindowStyle Hidden -PassThru

# Nobody answers: a fake listener that accepts and stays silent.
$fake = New-Object IO.Pipes.NamedPipeServerStream($pipeName, 'InOut', 4, 'Byte', 'Asynchronous')
[void]$fake.BeginWaitForConnection($null, $null)
$code = Send (Encode @{ v = 1; title = 'never shown' })
Check 'exit code 2 when the listener does not answer' ($code -eq 2) "got $code"
$fake.Dispose()

# Holding the mutex keeps the real listener from starting; a fake one answers after 10.5 seconds.
$slow = Start-Mode "-Mode launch -Herdr `"$fakeHerdr`" -Payload $(Encode @{ v = 1; title = 'never shown' })"
$early = $slow.WaitForExit(10500)
$fake = New-Object IO.Pipes.NamedPipeServerStream($pipeName, 'InOut', 1, 'Byte', 'Asynchronous')
$connection = $fake.BeginWaitForConnection($null, $null)
if ($connection.AsyncWaitHandle.WaitOne(8000)) {
    $fake.EndWaitForConnection($connection)
    [void](New-Object IO.StreamReader($fake)).ReadLine()
    $fake.Write([byte[]](111, 107, 10), 0, 3) # ok
    [void]$slow.WaitForExit(5000)
}
Check 'the launcher waits longer while the listener starts' (-not $early -and $slow.HasExited -and $slow.ExitCode -eq 0) "got $($slow.ExitCode)"
$fake.Dispose()
# The launcher left a listener waiting for the mutex: it must give up first, or it would take over.
function Get-Listeners { @(Get-CimInstance Win32_Process -Filter "Name='powershell.exe'" | Where-Object { $_.CommandLine -like "*$script*-Mode listen*" }) }
for ($i = 0; $i -lt 40 -and (Get-Listeners).Count; $i++) { Start-Sleep -Milliseconds 500 }
$mutex.ReleaseMutex()

$listener = Start-Listener 30; $started = Get-Date
$sq = [string][char]39; $dq = [string][char]34; $tick = [string][char]96
$emoji = [char]::ConvertFromUtf32(0x1F680); $accent = [string][char]0xF1
$title = "T2 $dq$sq<b>&amp;</b> `$(calc) $tick$emoji$accent"
$body = "line 1 </text><text>x`nline 2 %USERNAME% ; & | {0} \ `$env:TEMP"
$launches = @(
    (Start-Mode "-Mode launch -Payload $(Encode @{ v = 1; title = $title; body = $body })"),
    (Start-Mode "-Mode launch -Payload $(Encode @{ v = 1; title = 'T2 title only' })"),
    (Start-Mode "-Mode launch -Payload $(Encode @{ v = 1; title = 'T2 third' })"))
$launches | ForEach-Object { [void]$_.WaitForExit(20000) }
$codes = ($launches | ForEach-Object ExitCode) -join ','
Check 'exit code 0 for three notifications at once' ($codes -eq '0,0,0') "got $codes"
$shown = Get-Shown
$left = if ($shown) { ($shown[0].ExpirationTime - [DateTimeOffset]::Now).TotalSeconds } else { 0 }
Check 'Windows knows when each notification expires' ($left -gt 5 -and $left -le 30) "got $left"
Check 'every notification is shown once' ($shown.Count -eq 3) "got $($shown.Count)"
$main = $shown | Where-Object { (Get-Texts $_)[0] -eq $title }
Check 'notificaciones-windows:R1.4 title and body are shown' ($main -and (Get-Texts $main)[1] -ceq $body)
Check 'notificaciones-windows:R6.1 special characters arrive as literal text' ($main -and (Get-Texts $main)[0] -ceq $title)
Check 'notificaciones-windows:R6.2 nothing in the text runs as code' ($main -and (Get-Texts $main)[1].Contains('$env:TEMP') -and (Get-Texts $main)[0].Contains('$(calc)'))
Check 'notificaciones-windows:R6.3 nothing in the text becomes markup' ($main -and $main.Content.GetElementsByTagName('b').Count -eq 0 -and (Get-Texts $main).Count -eq 2)
$loud = @($shown | Where-Object { $_.Content.GetElementsByTagName('audio').Item(0).GetAttribute('silent') -ne 'true' })
Check 'notificaciones-windows:R7.1 notifications have no sound' ($shown.Count -gt 0 -and $loud.Count -eq 0)

$second = Start-Mode '-Mode listen -LifeSeconds 5'
[void]$second.WaitForExit(10000)
Check 'a second listener ends by itself' ($second.ExitCode -eq 0 -and -not $listener.HasExited) "got $($second.ExitCode)"
Check 'the app id exists while listening' (Test-Path $key)
$arguments = '{"terminal":"t7","note":"a \"b\" c:\\d\\ ' + $accent + '"}'
$sent = @(
    @{ v = 1; title = 'T7 action'; action = @{ name = 'agent.focus'; args = $arguments } },
    @{ v = 1; title = 'T7 fails'; action = @{ name = 'fails' } },
    @{ v = 1; title = 'T7 plain' }) | ForEach-Object { Start-Mode "-Mode launch -Payload $(Encode $_)" }
$sent | ForEach-Object { [void]$_.WaitForExit(20000) }
$byTitle = @{}; Get-Shown | ForEach-Object { $byTitle[(Get-Texts $_)[0]] = $_ }
Start-Sleep -Milliseconds 300
Check 'notificaciones-windows:R5.6 no action runs without a click' (@(Get-Calls).Count -eq 0 -and $byTitle['T7 action'])
Send-Click $byTitle['T7 plain']; Start-Sleep -Milliseconds 500
Check 'notificaciones-windows:R5.4 a click without an action runs nothing' (@(Get-Calls).Count -eq 0)
Send-Click $byTitle['T7 action']; Send-Click $byTitle['T7 action']; Wait-Calls 1
$calls = @(Get-Calls)
Check 'notificaciones-windows:R5.1 a click runs the action once, with its arguments intact' ($calls.Count -eq 1 -and $calls[0] -ceq "do`nagent.focus`n$arguments") "got $($calls -join ' / ')"
Send-Click $byTitle['T7 fails']; Wait-Calls 2
[Click]::Send((Get-ItemProperty $key).CustomActivator, 'unknown'); Start-Sleep -Milliseconds 200
Check 'a failed action and an unknown click do not stop the listener' (@(Get-Calls).Count -eq 2 -and -not $listener.HasExited)
Check 'clicked notifications are gone' (@(Get-Shown | Where-Object { (Get-Texts $_)[0] -like 'T7*' }).Count -eq 0)

$codes = @('not-json', (Encode @{ v = 2; title = 'x' }), (Encode @{ v = 1 })) | ForEach-Object { Start-Mode "-Mode launch -Payload $_" }
$codes | ForEach-Object { [void]$_.WaitForExit(20000) }
$codes = @($codes | ForEach-Object ExitCode)
Check 'exit code 1 for payloads it can not show' (($codes -join ',') -eq '1,1,1') "got $($codes -join ',')"
[void]$listener.WaitForExit(45000)
Check 'the listener ends by itself' ($listener.HasExited -and $listener.ExitCode -eq 0) "after $([int]((Get-Date) - $started).TotalSeconds) s"
Check 'the app id is removed at the end' (-not (Test-Path $key))
Start-Sleep -Milliseconds 500 # Windows takes a moment to hide them
Check 'expired notifications are gone' (@(Get-Shown).Count -eq 0)

# One clicked, the other cleared from the notification center: nothing is left to wait for.
$listener = Start-Listener 60
$codes = "$(Send (Encode @{ v = 1; title = 'T8 clicked' })),$(Send (Encode @{ v = 1; title = 'T8 removed'; action = @{ name = 'late' } }))"
Start-Sleep -Seconds 9 # until both leave the screen
$byTitle = @{}; Get-Shown | ForEach-Object { $byTitle[(Get-Texts $_)[0]] = $_ }
Check 'notificaciones-windows:R5.1 notifications wait in the notification center' ($codes -eq '0,0' -and $byTitle.Count -eq 2 -and -not $listener.HasExited)
Send-Click $byTitle['T8 clicked']
Start-Sleep -Seconds 7
Check 'the listener stays while one is pending' (-not $listener.HasExited)
$removed = $byTitle['T8 removed'].Content.DocumentElement.GetAttribute('launch'); $before = @(Get-Calls).Count
[Windows.UI.Notifications.ToastNotificationManager]::History.Clear($appId)
Start-Sleep -Seconds 2
[Click]::Send((Get-ItemProperty $key).CustomActivator, $removed)
Wait-Calls ($before + 1)
Check 'notificaciones-windows:R5.1 a click that arrives after Windows removes the notification still counts' (@(Get-Calls).Count -eq $before + 1)
Check 'the listener ends when none is pending' (Wait-End $listener 45)

$listener = Start-Listener 60
$code = Send (Encode @{ v = 1; title = 'T8 cleared' })
Start-Sleep -Seconds 9
[Windows.UI.Notifications.ToastNotificationManager]::History.Clear($appId)
Check 'the listener ends when the last one is cleared' ($code -eq 0 -and -not $listener.HasExited -and (Wait-End $listener 45))

$listener = Start-Listener 60
$code = Send (Encode @{ v = 1; title = 'T8 files' })
(Get-Item $script).LastWriteTime = Get-Date
Check 'the listener ends when the mod files change' ($code -eq 0 -and (Wait-End $listener 5) -and @(Get-Shown).Count -eq 0)

$listener = Start-Listener 60
$code = Send (Encode @{ v = 1; title = 'T8 closing' })
$app.Kill()
Check 'notificaciones-windows:R5.6 closing herdr-app takes everything down' ($code -eq 0 -and (Wait-End $listener 5) -and @(Get-Shown).Count -eq 0)
} finally {
    # Without "herdr-app" the listener ends by itself and cleans up.
    if ($app -and -not $app.HasExited) { $app.Kill(); [void]$app.WaitForExit(5000) }
    if ($listener) { [void]$listener.WaitForExit(10000) }
    Remove-Item $work -Recurse -Force -ErrorAction SilentlyContinue
}
if ($script:failures) { "$script:failures failed"; exit 1 }
'all passed'
