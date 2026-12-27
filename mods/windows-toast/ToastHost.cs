// Proceso de escucha: muestra las notificaciones y recibe sus clics.
// Lo compila toast.ps1 al arrancar, con el compilador de .NET Framework (C# 5).
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Pipes;
using System.Runtime.InteropServices;
using System.Security.AccessControl;
using System.Security.Principal;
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
    public const string ActivatorId = "5d0c7c0a-6f0e-4d8b-8a37-2b7a4b7e91c4";

    // Solo la forma. Los textos se añaden como nodos, nunca dentro de esta cadena.
    const string Template =
        "<toast><visual><binding template='ToastGeneric'><text/><text/></binding></visual><audio silent='true'/></toast>";
    const int NotFound = unchecked((int)0x80070490);
    const int FailedMarginMs = 500;

    static readonly object Gate = new object();
    static readonly Dictionary<string, ToastNotification> Pending = new Dictionary<string, ToastNotification>();
    static readonly HashSet<string> Cancelled = new HashSet<string>();
    static readonly ManualResetEvent Stop = new ManualResetEvent(false);
    static ToastNotifier notifier;
    static DateTime lastDelivery;
    static int active;

    // Atiende la canalización hasta que pasa lifeSeconds sin entregas o cambia un fichero del mod.
    public static void Run(string appId, string pipeName, string[] watchedFiles, int lifeSeconds)
    {
        var com = new RegistrationServices();
        int cookie = com.RegisterTypeForComClients(
            typeof(ToastActivator), RegistrationClassContext.LocalServer, RegistrationConnectionType.MultipleUse);
        try
        {
            notifier = ToastNotificationManager.CreateToastNotifier(appId);
            lastDelivery = DateTime.UtcNow;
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
                bool changed = Version(watchedFiles) != version;
                // Con el cerrojo: así ninguna entrega se cuela entre la decisión y el cierre.
                lock (Gate)
                {
                    if (changed || (DateTime.UtcNow - lastDelivery).TotalSeconds > lifeSeconds) Stop.Set();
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

    public static void Clicked(string id)
    {
        lock (Gate) Pending.Remove(id);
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

        string setting = Setting();
        if (setting != null) return "fail notifications are " + setting;

        var toast = new ToastNotification(Document(id, title, body));
        var failed = new ManualResetEvent(false);
        int failure = 0;
        toast.Failed += delegate(ToastNotification sender, ToastFailedEventArgs e)
        {
            failure = e.ErrorCode.HResult;
            failed.Set();
        };
        toast.Dismissed += delegate(ToastNotification sender, ToastDismissedEventArgs e)
        {
            // TimedOut solo la quita de la pantalla: sigue en el Centro de notificaciones.
            if (e.Reason != ToastDismissalReason.TimedOut) lock (Gate) Pending.Remove(id);
        };

        lock (Gate)
        {
            if (Stop.WaitOne(0)) return null;
            if (Cancelled.Remove(id)) return "fail cancelled";
            Pending[id] = toast;
            lastDelivery = DateTime.UtcNow;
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
            ToastNotification toast;
            if (Pending.TryGetValue(id, out toast))
            {
                Pending.Remove(id);
                notifier.Hide(toast);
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

    static void HideAll()
    {
        lock (Gate)
        {
            foreach (ToastNotification toast in new List<ToastNotification>(Pending.Values))
            {
                try { notifier.Hide(toast); }
                catch (Exception) { /* Ya no está: no hay nada que retirar. */ }
            }
            Pending.Clear();
        }
    }
}
