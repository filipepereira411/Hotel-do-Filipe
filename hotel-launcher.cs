// Código-fonte do hotel.exe.
// Compilado por build-hotel-exe.ps1 com o HTML embebido como recurso.
// Requer apenas .NET Framework 4.x (presente no Windows 7 ou superior).
using System;
using System.IO;
using System.Net;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Windows.Forms;

internal static class Program
{
    private const string Token = "__EXE_B64__";
    private const string ResourceName = "HotelFilipe.html";
    private const int FirstPort = 3009;
    private const int LastPort = 3019;

    private static string html;
    private static HttpListener listener;
    private static string url;
    private static NotifyIcon tray;

    private static string PortFile
    {
        get
        {
            string dir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "HotelFilipe");
            Directory.CreateDirectory(dir);
            return Path.Combine(dir, "port.txt");
        }
    }

    [STAThread]
    private static void Main(string[] args)
    {
        html = ReadHtml();

        // O HTML embebido contém um marcador; substitui-se pelo base64 deste próprio exe
        // para que o botão de download funcione também na app servida pelo executável.
        try
        {
            string b64 = Convert.ToBase64String(File.ReadAllBytes(Application.ExecutablePath));
            html = html.Replace(Token, b64);
        }
        catch (Exception)
        {
            // Sem base64 o botão esconde-se sozinho; a aplicação continua a funcionar.
        }

        bool noBrowser = Array.Exists(args, a => string.Equals(a, "--no-browser", StringComparison.OrdinalIgnoreCase));
        int port = ChoosePort();
        url = "http://127.0.0.1:" + port + "/";
        StartServer(port);
        if (!noBrowser) OpenBrowser();

        Application.EnableVisualStyles();
        tray = new NotifyIcon();
        try { tray.Icon = System.Drawing.Icon.ExtractAssociatedIcon(Application.ExecutablePath); }
        catch (Exception) { tray.Icon = System.Drawing.SystemIcons.Application; }
        tray.Text = "Hotel do Filipe";
        tray.Visible = true;

        ContextMenu menu = new ContextMenu();
        menu.MenuItems.Add("Abrir no browser", delegate { OpenBrowser(); });
        menu.MenuItems.Add("Sair", delegate { Application.Exit(); });
        tray.ContextMenu = menu;

        Application.Run();
        tray.Visible = false;
        tray.Dispose();
        if (listener != null) listener.Stop();
    }

    private static string ReadHtml()
    {
        using (Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(ResourceName))
        {
            if (stream == null) throw new InvalidOperationException("HTML embebido em falta.");
            using (StreamReader reader = new StreamReader(stream, Encoding.UTF8))
                return reader.ReadToEnd();
        }
    }

    private static int ChoosePort()
    {
        int preferred = FirstPort;
        try
        {
            string saved = File.ReadAllText(PortFile).Trim();
            int parsed;
            if (int.TryParse(saved, out parsed) && parsed >= FirstPort && parsed <= LastPort)
                preferred = parsed;
        }
        catch (Exception) { }

        int range = LastPort - FirstPort + 1;
        for (int i = 0; i < range; i++)
        {
            int port = FirstPort + ((preferred - FirstPort + i) % range);
            if (CanListen(port))
            {
                try { File.WriteAllText(PortFile, port.ToString()); }
                catch (Exception) { }
                return port;
            }
        }
        throw new InvalidOperationException("Não foi possível iniciar o servidor local.");
    }

    private static bool CanListen(int port)
    {
        HttpListener test = new HttpListener();
        try
        {
            test.Prefixes.Add("http://127.0.0.1:" + port + "/");
            test.Start();
            return true;
        }
        catch (Exception)
        {
            return false;
        }
        finally
        {
            if (test.IsListening) test.Stop();
            test.Close();
        }
    }

    private static void StartServer(int port)
    {
        listener = new HttpListener();
        listener.Prefixes.Add("http://127.0.0.1:" + port + "/");
        listener.Start();

        ThreadPool.QueueUserWorkItem(delegate
        {
            while (listener.IsListening)
            {
                HttpListenerContext context;
                try { context = listener.GetContext(); }
                catch (Exception) { break; }

                ThreadPool.QueueUserWorkItem(delegate(object state)
                {
                    HttpListenerContext ctx = (HttpListenerContext)state;
                    try
                    {
                        if (ctx.Request.Url.AbsolutePath != "/")
                        {
                            ctx.Response.StatusCode = 204;
                        }
                        else
                        {
                            byte[] body = Encoding.UTF8.GetBytes(html);
                            ctx.Response.ContentType = "text/html; charset=utf-8";
                            ctx.Response.ContentLength64 = body.Length;
                            ctx.Response.OutputStream.Write(body, 0, body.Length);
                        }
                    }
                    catch (Exception)
                    {
                        ctx.Response.Abort();
                    }
                    finally
                    {
                        ctx.Response.Close();
                    }
                }, context);
            }
        });
    }

    private static void OpenBrowser()
    {
        try { System.Diagnostics.Process.Start(url); }
        catch (Exception) { }
    }
}
