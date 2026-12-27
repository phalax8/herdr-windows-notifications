# Shows windows-toast notifications. ASCII only: PowerShell 5.1 misreads UTF-8 without BOM.
#   -Mode launch  hands one notification to the listener, starting it when needed
#   -Mode listen  the listener: a single process that shows every notification
# Launch exit codes: 0 shown, 1 Windows or the listener refused it, 2 no answer in time.
param(
    [Parameter(Mandatory = $true)][ValidateSet('launch', 'listen')][string]$Mode,
    [string]$Payload = '',
    # Only the tests change these: how long a notification can be clicked, and herdr-app itself.
    [int]$LifeSeconds = 1800,
    [string]$Herdr = "$env:LOCALAPPDATA\Programs\herdr-app\herdr-app.exe"
)
$ErrorActionPreference = 'Stop'
$session = [Diagnostics.Process]::GetCurrentProcess().SessionId
$pipeName = "herdr-windows-toast-$session"

function Exit-Launch([int]$Code, [string]$Reason) {
    if ($Reason) { [Console]::Error.WriteLine($Reason) }
    exit $Code
}

# Sends one request. Returns the answer, or $null without one; $script:connected tells
# a missing listener from one that didn't answer.
function Send-Request([string]$Request, [int]$ConnectMs, [int]$AnswerMs) {
    $pipe = New-Object IO.Pipes.NamedPipeClientStream('.', $pipeName, [IO.Pipes.PipeDirection]::InOut, [IO.Pipes.PipeOptions]::Asynchronous)
    $script:connected = $false
    try {
        $pipe.Connect($ConnectMs)
        $script:connected = $true
        $clock = [Diagnostics.Stopwatch]::StartNew()
        # The write has a limit too: it blocks when a stuck listener doesn't read.
        $bytes = [Text.Encoding]::ASCII.GetBytes("$Request`n")
        if (-not $pipe.WriteAsync($bytes, 0, $bytes.Length).Wait([Math]::Max($AnswerMs, 1))) { return $null }
        $answer = (New-Object IO.StreamReader($pipe)).ReadLineAsync()
        if ($answer.Wait([Math]::Max($AnswerMs - $clock.ElapsedMilliseconds, 1))) { return $answer.Result }
        return $null
    } catch {
        return $null
    } finally {
        $pipe.Dispose()
    }
}

function Invoke-Launch {
    if ($Payload -notmatch '^[\x21-\x7e]+$') { Exit-Launch 1 'bad payload' }
    $id = [guid]::NewGuid().ToString('N')
    $clock = [Diagnostics.Stopwatch]::StartNew()
    $limit = 10000
    $startLimit = 16000 # while the listener starts: slow when the computer is busy
    $listener = $null
    while ($clock.ElapsedMilliseconds -lt $limit) {
        $answer = Send-Request "show $id $Payload" 100 ($limit - $clock.ElapsedMilliseconds)
        if ($answer -eq 'ok') { Exit-Launch 0 }
        if ($answer) { Exit-Launch 1 $answer }
        if ($script:connected) { continue } # it's ending or stuck: try again until the limit
        # Exit code 0 means another listener was running, and it may be gone by now.
        if ($listener -and $listener.HasExited -and $listener.ExitCode -ne 0) {
            Exit-Launch 1 "listener failed with code $($listener.ExitCode)"
        }
        if (-not $listener -or $listener.HasExited) {
            $arguments = "-MTA -NoProfile -NonInteractive -ExecutionPolicy Bypass -File `"$PSCommandPath`" -Mode listen -Herdr `"$Herdr`""
            $listener = Start-Process "$PSHOME\powershell.exe" -ArgumentList $arguments -WindowStyle Hidden -PassThru
            [void]$listener.Handle # keeps ExitCode readable after it ends
            $limit = $startLimit
        }
    }
    [void](Send-Request "cancel $id" 200 500)
    Exit-Launch 2 'the listener did not answer in time'
}

function Get-HostType([string]$Source) {
    $metadata = "$env:WINDIR\System32\WinMetadata"
    $options = New-Object System.CodeDom.Compiler.CompilerParameters
    $options.GenerateInMemory = $true
    $references = @('System.dll', 'System.Core.dll', 'System.Web.Extensions.dll')
    $references += 'Windows.UI', 'Windows.Data', 'Windows.Foundation' | ForEach-Object { "$metadata\$_.winmd" }
    $references += 'System.Runtime', 'System.Runtime.WindowsRuntime', 'System.Runtime.InteropServices.WindowsRuntime' |
        ForEach-Object { [Reflection.Assembly]::LoadWithPartialName($_).Location }
    foreach ($reference in $references) { [void]$options.ReferencedAssemblies.Add($reference) }
    # Add-Type can't reference .winmd files; the provider can.
    $result = (New-Object Microsoft.CSharp.CSharpCodeProvider).CompileAssemblyFromSource($options, [IO.File]::ReadAllText($Source))
    if ($result.Errors.HasErrors) {
        [Console]::Error.WriteLine(($result.Errors | Out-String))
        return $null
    }
    return $result.CompiledAssembly.GetType('ToastHost')
}

# Exit codes: 0 done or another listener is running, 10 compile error, 11 no registry key,
# 12 herdr-app not found, 1 anything else.
function Invoke-Listen {
    if (-not (Test-Path -LiteralPath $Herdr)) { exit 12 }
    $mutex = New-Object Threading.Mutex($false, "Local\$pipeName")
    # Waiting covers a listener that is just ending.
    try { $owned = $mutex.WaitOne(3000) } catch [Threading.AbandonedMutexException] { $owned = $true }
    if (-not $owned) { exit 0 }
    $appId = 'Herdr.WindowsToast'
    $key = "HKCU:\Software\Classes\AppUserModelId\$appId"
    try {
        $source = "$PSScriptRoot\ToastHost.cs"
        $type = Get-HostType $source
        if (-not $type) { exit 10 }
        try {
            [void](New-Item $key -Force)
            Set-ItemProperty $key DisplayName 'Herdr'
            Set-ItemProperty $key CustomActivator "{$($type::ActivatorId)}"
        } catch { exit 11 }
        $type::Run($appId, $pipeName, [string[]]@($PSCommandPath, $source), $Herdr, $LifeSeconds)
    } finally {
        if (Test-Path $key) { Remove-Item $key -Recurse -Force }
        $mutex.ReleaseMutex()
    }
}

if ($Mode -eq 'launch') { Invoke-Launch } else { Invoke-Listen }
