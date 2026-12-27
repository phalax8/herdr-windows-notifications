// Proceso de escucha: muestra las notificaciones y recibe sus clics.
// Lo compila toast.ps1 al arrancar, con el compilador de .NET Framework (C# 5).
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Pipes;
using System.Runtime.InteropServices;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;
using Windows.Data.Xml.Dom;
using Windows.UI.Notifications;

[assembly: ComVisible(true)]

[ComImport, Guid("53E31837-6600-4A81-9395-75CFFE746F94"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
public interface INotificationActivationCallback
{
    void Activate(
        [MarshalAs(UnmanagedType.LPWStr)] string appId,
        [MarshalAs(UnmanagedType.LPWStr)] string arguments,
        IntPtr data,
        uint count);
}

[ComVisible(true), ClassInterface(ClassInterfaceType.None), Guid(ToastHost.ActivatorId)]
public class ToastActivator : INotificationActivationCallback
{
    public void Activate(string appId, string arguments, IntPtr data, uint count)
    {
        ToastHost.Clicked(arguments);
    }
}

public static class ToastHost
{
    // Lo que hace falta de cada notificación que aún se puede pulsar.
    class Entry
    {
        public ToastNotification Toast;
        public string Command;
        public string Arguments;
        public DateTime Expires;
        public DateTime? Hidden; // Cuándo dejó la pantalla.
        public DateTime? Missing; // Desde cuándo falta en el Centro de notificaciones.
    }

    [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr window);
    [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr window, int command);
    [DllImport("user32.dll")] static extern bool IsIconic(IntPtr window);
    const int Restore = 9;

    public const string ActivatorId = "5d0c7c0a-6f0e-4d8b-8a37-2b7a4b7e91c4";

    // Solo la forma. Los textos se añaden como nodos, nunca dentro de esta cadena.
    const string Template =
        "<toast><visual><binding template='ToastGeneric'><text/><text/></binding></visual><audio silent='true'/></toast>";
    const int NotFound = unchecked((int)0x80070490);
    const int FailedMarginMs = 500;

    static readonly object Gate = new object();
    static readonly Dictionary<string, Entry> Pending = new Dictionary<string, Entry>();
    static readonly HashSet<string> Cancelled = new HashSet<string>();
    static readonly ManualResetEvent Stop = new ManualResetEvent(false);
    static ToastNotifier notifier;
    static string herdr;
    static string app;
    // Margen sin nada pendiente antes de terminar: deja acabar la acción de un clic
    // y aprovecha el proceso si llega otra notificación enseguida.
    const int IdleSeconds = 5;
    static readonly int Session = Process.GetCurrentProcess().SessionId;
    const int MissingSeconds = 5;
    // Si se vacía el Centro con el aviso en pantalla, Windows no avisa de que la ha quitado.
    const int MissingOnScreenSeconds = 30;
    static DateTime lastActivity;
    static int life;
    static int active;

    // Atiende la canalización mientras haya notificaciones pendientes. También termina, y las
    // retira, si se cierra herdr-app o cambia un fichero del mod.
    public static void Run(string appId, string pipeName, string[] watchedFiles, string herdrPath, int lifeSeconds)
    {
        herdr = herdrPath;
        life = lifeSeconds;
        var com = new RegistrationServices();
        int cookie = com.RegisterTypeForComClients(
            typeof(ToastActivator), RegistrationClassContext.LocalServer, RegistrationConnectionType.MultipleUse);
        try
        {
            app = appId;
            notifier = ToastNotificationManager.CreateToastNotifier(appId);
            lastActivity = DateTime.UtcNow;
            string version = Version(watchedFiles);
            Exception failure = null;
            var accept = new Thread(delegate()
            {
                // Sin canalización no hay nada que escuchar: termina y deja limpiar a Run.
                try { Accept(pipeName); }
                catch (Exception error) { failure = error; }
                finally { Stop.Set(); }
            });
            accept.IsBackground = true;
            accept.Start();

            while (!Stop.WaitOne(1000))
            {
                bool ended = Version(watchedFiles) != version || !HerdrRuns();
                HashSet<string> listed = Listed();
                // Con el cerrojo: así ninguna entrega se cuela entre la decisión y el cierre.
                lock (Gate)
                {
                    Prune(listed);
                    bool idle = Pending.Count == 0 && Thread.VolatileRead(ref active) == 0
                        && (DateTime.UtcNow - lastActivity).TotalSeconds > IdleSeconds;
                    if (ended || idle) Stop.Set();
                }
            }

            accept.Join(2000);
            for (int i = 0; i < 30 && Thread.VolatileRead(ref active) > 0; i++) Thread.Sleep(100);
            HideAll();
            if (failure != null) throw new InvalidOperationException("the pipe failed", failure);
        }
        finally
        {
            com.UnregisterTypeForComClients(cookie);
        }
    }

    // Un clic. Un identificador que no está pendiente no hace nada.
    public static void Clicked(string id)
    {
        Entry entry;
        lock (Gate)
        {
            if (id == null || !Pending.TryGetValue(id, out entry)) return;
            Pending.Remove(id);
            lastActivity = DateTime.UtcNow;
        }
        // Primero la ventana: Windows solo deja traerla al frente mientras atiende el clic,
        // y así un fallo de la acción no lo impide.
        try { BringToFront(); }
        catch (Exception error) { Log("window: " + error.Message); }
        try { notifier.Hide(entry.Toast); }
        catch (Exception) { /* Windows ya la ha quitado. */ }
        if (entry.Command != null) ThreadPool.QueueUserWorkItem(delegate { RunAction(entry); });
    }

    static void BringToFront()
    {
        foreach (Process process in Process.GetProcessesByName(Path.GetFileNameWithoutExtension(herdr)))
        {
            using (process)
            {
                IntPtr window = process.MainWindowHandle;
                if (window == IntPtr.Zero) continue;
                if (IsIconic(window)) ShowWindow(window, Restore);
                SetForegroundWindow(window);
                return;
            }
        }
    }

    static void RunAction(Entry entry)
    {
        try
        {
            string arguments = "do " + Quote(entry.Command);
            if (entry.Arguments != null) arguments += " " + Quote(entry.Arguments);
            var start = new ProcessStartInfo(herdr, arguments);
            start.UseShellExecute = false;
            start.CreateNoWindow = true;
            using (Process process = Process.Start(start))
            {
                if (!process.WaitForExit(10000)) Log("action: no answer");
                else if (process.ExitCode != 0) Log("action: exit code " + process.ExitCode);
            }
        }
        catch (Exception error)
        {
            Log("action: " + error.Message);
        }
    }

    // Un argumento tal como lo separa CommandLineToArgvW: las barras solo se doblan ante comillas.
    static string Quote(string argument)
    {
        var quoted = new StringBuilder("\"");
        int slashes = 0;
        foreach (char c in argument)
        {
            if (c == '\\') { slashes++; continue; }
            quoted.Append('\\', c == '"' ? slashes * 2 + 1 : slashes).Append(c);
            slashes = 0;
        }
        return quoted.Append('\\', slashes * 2).Append('"').ToString();
    }

    // La escucha no tiene consola: se lee con DebugView. Nunca lleva el texto de la notificación.
    static void Log(string message)
    {
        Debugger.Log(0, null, "windows-toast: " + message + "\n");
    }

    static string Version(string[] files)
    {
        var parts = new List<string>();
        foreach (string file in files) parts.Add(File.GetLastWriteTimeUtc(file).Ticks.ToString());
        return string.Join("|", parts);
    }

    static void Accept(string pipeName)
    {
        var security = new PipeSecurity();
        security.AddAccessRule(new PipeAccessRule(
            WindowsIdentity.GetCurrent().User, PipeAccessRights.FullControl, AccessControlType.Allow));
        while (!Stop.WaitOne(0))
        {
            var pipe = new NamedPipeServerStream(
                pipeName, PipeDirection.InOut, NamedPipeServerStream.MaxAllowedServerInstances,
                PipeTransmissionMode.Byte, PipeOptions.Asynchronous, 4096, 4096, security);
            try
            {
                // También puede fallar aquí, si el cliente se conecta y se va enseguida.
                IAsyncResult wait = pipe.BeginWaitForConnection(null, null);
                if (WaitHandle.WaitAny(new[] { Stop, wait.AsyncWaitHandle }) == 0)
                {
                    pipe.Dispose();
                    return;
                }
                pipe.EndWaitForConnection(wait);
            }
            catch (IOException)
            {
                pipe.Dispose();
                continue;
            }
            Interlocked.Increment(ref active);
            ThreadPool.QueueUserWorkItem(delegate { Serve(pipe); });
        }
    }

    // Una petición por conexión: "show <id> <carga>" o "cancel <id>".
    static void Serve(NamedPipeServerStream pipe)
    {
        try
        {
            using (pipe)
            {
                var reader = new StreamReader(pipe);
                var writer = new StreamWriter(pipe);
                string[] request = (reader.ReadLine() ?? "").Split(new[] { ' ' }, 3);
                string answer;
                try
                {
                    if (request[0] == "show" && request.Length == 3) answer = Show(request[1], request[2]);
                    else if (request[0] == "cancel" && request.Length == 2) answer = Cancel(request[1]);
                    else answer = "fail bad request";
                }
                catch (Exception error)
                {
                    // Sin el mensaje: podría incluir el texto de la notificación.
                    answer = "fail " + error.GetType().Name + " 0x" + error.HResult.ToString("X8");
                }
                // Sin respuesta, el lanzador lo intenta otra vez, con una escucha nueva.
                if (answer == null) return;
                writer.WriteLine(answer);
                writer.Flush();
                pipe.WaitForPipeDrain();
            }
        }
        catch (IOException)
        {
            // El lanzador ya no espera la respuesta.
        }
        finally
        {
            Interlocked.Decrement(ref active);
        }
    }

    // "ok", "fail <motivo>" o null si la escucha está terminando.
    static string Show(string id, string encoded)
    {
        var data = new JavaScriptSerializer().DeserializeObject(Uri.UnescapeDataString(encoded)) as Dictionary<string, object>;
        if (data == null || !data.ContainsKey("v") || !1.Equals(data["v"])) return "fail unknown payload";
        string title = Text(data, "title");
        string body = Text(data, "body");
        if (title == null && body == null) return "fail empty payload";
        object value;
        data.TryGetValue("action", out value);
        var action = value as Dictionary<string, object> ?? new Dictionary<string, object>();
        string command = Text(action, "name");
        // Un nombre con guion sería una opción de herdr-app, no un comando.
        if (command != null && command.StartsWith("-")) return "fail bad action";

        string setting = Setting();
        if (setting != null) return "fail notifications are " + setting;

        var toast = new ToastNotification(Document(id, title, body));
        toast.Tag = id;
        DateTime expires = DateTime.UtcNow.AddSeconds(life);
        // Si este proceso muere antes de tiempo, Windows la retira igualmente.
        toast.ExpirationTime = new DateTimeOffset(expires);
        var failed = new ManualResetEvent(false);
        int failure = 0;
        toast.Failed += delegate(ToastNotification sender, ToastFailedEventArgs e)
        {
            failure = e.ErrorCode.HResult;
            failed.Set();
        };
        // Fuera de la pantalla puede seguir en el Centro de notificaciones, también al cerrarla
        // con la X (UserCanceled). Prune la olvida cuando deja de figurar en él.
        toast.Dismissed += delegate(ToastNotification sender, ToastDismissedEventArgs e)
        {
            lock (Gate)
            {
                Entry entry;
                if (Pending.TryGetValue(id, out entry) && !entry.Hidden.HasValue) entry.Hidden = DateTime.UtcNow;
            }
        };

        lock (Gate)
        {
            if (Stop.WaitOne(0)) return null;
            if (Cancelled.Remove(id)) return "fail cancelled";
            Pending[id] = new Entry { Toast = toast, Command = command, Arguments = Text(action, "args"), Expires = expires };
            lastActivity = DateTime.UtcNow;
            notifier.Show(toast);
        }
        if (!failed.WaitOne(FailedMarginMs)) return "ok";
        lock (Gate) Pending.Remove(id);
        return "fail Windows reported 0x" + failure.ToString("X8");
    }

    static string Cancel(string id)
    {
        lock (Gate)
        {
            Entry entry;
            if (Pending.TryGetValue(id, out entry))
            {
                Pending.Remove(id);
                notifier.Hide(entry.Toast);
            }
            else
            {
                Cancelled.Add(id);
            }
        }
        return "ok";
    }

    static XmlDocument Document(string id, string title, string body)
    {
        var document = new XmlDocument();
        document.LoadXml(Template);
        document.DocumentElement.SetAttribute("launch", id);
        XmlNodeList texts = document.GetElementsByTagName("text");
        var values = new List<string>();
        if (title != null) values.Add(title);
        if (body != null) values.Add(body);
        for (int i = 0; i < values.Count; i++) texts.Item((uint)i).AppendChild(document.CreateTextNode(values[i]));
        return document;
    }

    static string Text(Dictionary<string, object> data, string name)
    {
        object value;
        data.TryGetValue(name, out value);
        string text = value as string;
        return string.IsNullOrEmpty(text) ? null : text;
    }

    // null si Windows deja mostrar notificaciones; si no, el motivo.
    static string Setting()
    {
        try
        {
            NotificationSetting setting = notifier.Setting;
            return setting == NotificationSetting.Enabled ? null : setting.ToString();
        }
        catch (Exception error)
        {
            // Windows aún no conoce la aplicación: ocurre antes de la primera notificación.
            if (error.HResult == NotFound) return null;
            throw;
        }
    }

    // Solo cuenta en esta sesión de Windows: otra persona puede tener la suya abierta.
    static bool HerdrRuns()
    {
        bool runs = false;
        foreach (Process process in Process.GetProcessesByName(Path.GetFileNameWithoutExtension(herdr)))
        {
            using (process)
            {
                try { runs |= process.SessionId == Session; }
                catch (InvalidOperationException) { /* Acaba de terminar. */ }
            }
        }
        return runs;
    }

    // Las que siguen en el Centro de notificaciones, o null si Windows no lo dice.
    static HashSet<string> Listed()
    {
        try
        {
            var tags = new HashSet<string>();
            foreach (ToastNotification toast in ToastNotificationManager.History.GetHistory(app)) tags.Add(toast.Tag);
            return tags;
        }
        catch (Exception)
        {
            return null;
        }
    }

    // Olvida las que ya no se pueden pulsar: vencidas, o quitadas del Centro de
    // notificaciones, que no siempre avisa. Se llama con el cerrojo.
    static void Prune(HashSet<string> listed)
    {
        DateTime now = DateTime.UtcNow;
        foreach (var pair in new List<KeyValuePair<string, Entry>>(Pending))
        {
            Entry entry = pair.Value;
            if (now >= entry.Expires)
            {
                try { notifier.Hide(entry.Toast); }
                catch (Exception) { /* Windows ya la ha quitado. */ }
                Pending.Remove(pair.Key);
            }
            else if (listed == null || listed.Contains(pair.Key))
            {
                entry.Missing = null;
            }
            // Margen: tarda en pasar de la pantalla al Centro, y al pulsarla puede
            // desaparecer de él antes de que llegue el clic.
            else if (!entry.Missing.HasValue)
            {
                entry.Missing = now;
            }
            else if ((now - entry.Missing.Value).TotalSeconds
                > (entry.Hidden.HasValue ? MissingSeconds : MissingOnScreenSeconds))
            {
                Pending.Remove(pair.Key);
            }
        }
    }

    static void HideAll()
    {
        lock (Gate)
        {
            foreach (Entry entry in new List<Entry>(Pending.Values))
            {
                try { notifier.Hide(entry.Toast); }
                catch (Exception) { /* Ya no está: no hay nada que retirar. */ }
            }
            Pending.Clear();
        }
    }
}
