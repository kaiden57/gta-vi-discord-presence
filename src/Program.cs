// GTA VI Discord Rich Presence. Kept to C# 5 so the compiler that ships with Windows can build it.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.IO.Pipes;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows.Forms;

static class Program
{
    public static readonly string Dir = AppDomain.CurrentDomain.BaseDirectory;
    public static volatile string Status = "Starting";
    public static volatile bool Quit;

    [STAThread]
    static void Main()
    {
        bool first;
        using (new Mutex(true, "GtaViDiscordPresence", out first))
        {
            if (!first) return;
            try { File.Delete(Path.Combine(Dir, "presence.log")); } catch (IOException) { }

            var worker = new Thread(Worker.Run) { IsBackground = true };
            worker.Start();

            var menu = new ContextMenuStrip();
            var status = new ToolStripMenuItem("Starting") { Enabled = false };
            menu.Items.Add(status);
            menu.Items.Add("Open settings", null, delegate { Process.Start("notepad.exe", "\"" + Path.Combine(Dir, "config.ini") + "\""); });
            menu.Items.Add("Exit", null, delegate { Application.Exit(); });
            using (var icon = new NotifyIcon { Icon = SystemIcons.Application, ContextMenuStrip = menu, Visible = true })
            using (var timer = new System.Windows.Forms.Timer { Interval = 1000 })
            {
                timer.Tick += delegate
                {
                    string s = Status;
                    status.Text = s;
                    icon.Text = s.Length > 63 ? s.Substring(0, 63) : s;   // NotifyIcon's limit
                };
                timer.Start();
                Application.Run();
                icon.Visible = false;
            }
            Quit = true;
            worker.Join(3000);
        }
    }

    public static void SetStatus(string s)
    {
        if (s == Status) return;
        Status = s;
        try { File.AppendAllText(Path.Combine(Dir, "presence.log"), DateTime.Now.ToString("HH:mm:ss ") + s + "\r\n"); }
        catch (IOException) { }
    }
}

class Game
{
    public int Pid;
    public string Launcher;
    public string Folder;
    public DateTime StartedUtc;
}

static class Worker
{
    static readonly TimeSpan MinUpdateGap = TimeSpan.FromSeconds(15);   // Discord drops faster updates

    public static void Run()
    {
        Discord discord = null;
        string sent = null;
        int sentPid = 0;
        DateTime sentAt = DateTime.MinValue;

        while (!Program.Quit)
        {
            int waitSeconds = 3;
            try
            {
                Dictionary<string, string> cfg = ReadConfig();
                string id = Get(cfg, "client_id");
                Game game = FindGame();

                if (discord != null && (game == null || !discord.Alive || discord.ClientId != id))
                {
                    discord.Dispose();   // closing the pipe clears the presence
                    discord = null;
                    sent = null;
                }

                ulong parsed;
                if (!ulong.TryParse(id, out parsed)) Program.SetStatus("Add your client_id in config.ini");
                else if (game == null) Program.SetStatus("Waiting for GTA VI");
                else
                {
                    if (discord == null) discord = Discord.Connect(id);

                    string place = Get(cfg, "show_location") == "false" ? null : Location.Read(game, Get(cfg, "mods_folder"));
                    string activity = BuildActivity(game, place, cfg);
                    bool changed = activity != sent || game.Pid != sentPid;
                    if (changed && DateTime.UtcNow - sentAt >= MinUpdateGap)
                    {
                        discord.SetActivity(game.Pid, activity);
                        sent = activity;
                        sentPid = game.Pid;
                        sentAt = DateTime.UtcNow;
                    }
                    Program.SetStatus(discord.Error ?? (game.Launcher + " - " + (place ?? "no location")));
                }
            }
            catch (Exception e)
            {
                if (discord != null) discord.Dispose();
                discord = null;
                sent = null;
                Program.SetStatus(e.Message);
                waitSeconds = 15;   // Discord stops answering when it is retried too fast
            }
            for (int i = 0; i < waitSeconds * 4 && !Program.Quit; i++) Thread.Sleep(250);
        }
        if (discord != null) discord.Dispose();
    }

    static string BuildActivity(Game game, string place, Dictionary<string, string> cfg)
    {
        var a = new Dictionary<string, object>();
        a["details"] = place ?? "Playing GTA VI";
        if (Get(cfg, "show_launcher") != "false") a["state"] = game.Launcher;
        long start = (long)(game.StartedUtc - new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc)).TotalMilliseconds;
        a["timestamps"] = new Dictionary<string, object> { { "start", start } };
        string image = Get(cfg, "large_image");
        if (image != "") a["assets"] = new Dictionary<string, object> { { "large_image", image }, { "large_text", "Grand Theft Auto VI" } };
        return new JavaScriptSerializer().Serialize(a);
    }

    static Game FindGame()
    {
        foreach (string line in File.ReadAllLines(Path.Combine(Program.Dir, "launchers.txt")))
        {
            if (line.StartsWith("#")) continue;
            string[] f = line.Split('|');
            if (f.Length != 3 || f[0].Trim() == "") continue;
            foreach (Process p in Process.GetProcessesByName(f[0].Trim()))
                using (p)
                {
                    try
                    {
                        string exe = p.MainModule.FileName;
                        if (exe.IndexOf(f[1].Trim(), StringComparison.OrdinalIgnoreCase) < 0) continue;
                        return new Game { Pid = p.Id, Launcher = f[2].Trim(), Folder = Path.GetDirectoryName(exe), StartedUtc = p.StartTime.ToUniversalTime() };
                    }
                    catch (InvalidOperationException) { }              // it just closed
                    catch (System.ComponentModel.Win32Exception) { }   // not ours to read
                }
        }
        return null;
    }

    static Dictionary<string, string> ReadConfig()
    {
        var d = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (string line in File.ReadAllLines(Path.Combine(Program.Dir, "config.ini")))
        {
            int eq = line.IndexOf('=');
            if (eq > 0 && !line.StartsWith("#")) d[line.Substring(0, eq).Trim()] = line.Substring(eq + 1).Trim();
        }
        return d;
    }

    static string Get(Dictionary<string, string> d, string key)
    {
        string v;
        return d.TryGetValue(key, out v) ? v : "";
    }
}

static class Location
{
    class Place { public string Name, In; public double X, Y; }
    static readonly List<Place> Places = Load();

    static List<Place> Load()
    {
        var list = new List<Place>();
        using (var r = new StreamReader(Assembly.GetExecutingAssembly().GetManifestResourceStream("places.txt")))
        {
            string line;
            while ((line = r.ReadLine()) != null)
            {
                if (line.StartsWith("#")) continue;
                string[] f = line.Split('|');
                list.Add(new Place { Name = f[0], In = f[1], X = double.Parse(f[2], CultureInfo.InvariantCulture), Y = double.Parse(f[3], CultureInfo.InvariantCulture) });
            }
        }
        return list;
    }

    // Null when the mod has written nothing since this game started.
    public static string Read(Game game, string extraFolder)
    {
        string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        string roaming = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        var folders = new List<string> { Path.Combine(game.Folder, "mods"), Path.Combine(game.Folder, @"..\mods") };
        foreach (string n in new[] { "VODKA", "larp", "darner", "victory", "revictory", "minixs", "CNF-Larp-Community", "CNF-Larp-AMD" })
            folders.Add(Path.Combine(local, n, "mods"));
        folders.Add(Path.Combine(roaming, @"app.vglalala.vodka-rdna\mods"));
        if (extraFolder != "") folders.Insert(0, extraFolder);

        string newest = null;
        DateTime newestAt = game.StartedUtc;
        foreach (string folder in folders)
        {
            string file = Path.Combine(folder, @"scripts\discord-presence\location.json");
            if (!File.Exists(file)) continue;
            DateTime at = File.GetLastWriteTimeUtc(file);
            if (at > newestAt) { newest = file; newestAt = at; }
        }
        if (newest == null) return null;

        try
        {
            var pos = new JavaScriptSerializer().Deserialize<Dictionary<string, double>>(File.ReadAllText(newest));
            string text = "In " + Name(pos["x"], pos["y"]);
            // Mods stop while the pause menu is open, so an old file means a paused game.
            return DateTime.UtcNow - newestAt > TimeSpan.FromSeconds(20) ? text + " (paused)" : text;
        }
        catch (IOException) { return null; }   // the mod is replacing the file right now
    }

    // The map data has centre points, not borders, so this is the closest named area.
    static string Name(double x, double y)
    {
        Place best = null;
        double bestD = 3000.0 * 3000.0;
        foreach (Place p in Places)
        {
            double d = (p.X - x) * (p.X - x) + (p.Y - y) * (p.Y - y);
            if (d < bestD) { best = p; bestD = d; }
        }
        return best == null ? "Leonida" : best.Name + ", " + best.In;
    }
}

// Discord's local IPC: a named pipe with frames of [int32 opcode][int32 length][JSON].
class Discord : IDisposable
{
    public string ClientId;
    public volatile bool Alive = true;
    public volatile string Error;
    NamedPipeClientStream pipe;
    readonly object writeLock = new object();
    readonly ManualResetEvent ready = new ManualResetEvent(false);

    public static Discord Connect(string clientId)
    {
        string prefix = Environment.GetEnvironmentVariable("GTAVI_PRESENCE_PIPE") ?? "discord-ipc-";   // overridden by tests
        for (int i = 0; i < 10; i++)
        {
            var p = new NamedPipeClientStream(".", prefix + i, PipeDirection.InOut, PipeOptions.Asynchronous);
            try { p.Connect(200); }
            catch (TimeoutException) { p.Dispose(); continue; }
            catch (IOException) { p.Dispose(); continue; }

            var d = new Discord { ClientId = clientId, pipe = p };
            new Thread(d.ReadLoop) { IsBackground = true }.Start();
            d.Send(0, "{\"v\":1,\"client_id\":\"" + clientId + "\"}");
            if (d.ready.WaitOne(5000) && d.Alive) return d;
            string why = d.Error ?? "Discord did not answer";
            d.Dispose();
            throw new IOException(why);
        }
        throw new IOException("Discord is not running");
    }

    public void SetActivity(int pid, string activityJson)
    {
        Error = null;
        Send(1, "{\"cmd\":\"SET_ACTIVITY\",\"nonce\":\"" + Guid.NewGuid() + "\",\"args\":{\"pid\":" + pid + ",\"activity\":" + activityJson + "}}");
    }

    void Send(int op, string json)
    {
        byte[] body = Encoding.UTF8.GetBytes(json);
        var frame = new byte[8 + body.Length];
        BitConverter.GetBytes(op).CopyTo(frame, 0);
        BitConverter.GetBytes(body.Length).CopyTo(frame, 4);
        body.CopyTo(frame, 8);
        lock (writeLock) { pipe.Write(frame, 0, frame.Length); }
    }

    byte[] ReadExactly(int count)
    {
        var buf = new byte[count];
        for (int got = 0; got < count; )
        {
            int n = pipe.Read(buf, got, count - got);
            if (n == 0) throw new EndOfStreamException();
            got += n;
        }
        return buf;
    }

    void ReadLoop()
    {
        try
        {
            while (true)
            {
                byte[] head = ReadExactly(8);
                int op = BitConverter.ToInt32(head, 0), len = BitConverter.ToInt32(head, 4);
                if (len < 0 || len > 1 << 20) throw new IOException("bad frame");
                string json = Encoding.UTF8.GetString(ReadExactly(len));
                if (op == 3) { Send(4, json); continue; }   // ping, pong
                var msg = new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(json);
                object v;
                if (op == 2)
                {
                    Error = "Discord: " + (msg.TryGetValue("message", out v) ? v : "closed the connection");
                    break;
                }
                if (msg.TryGetValue("evt", out v) && (v as string) == "ERROR")
                {
                    var data = msg["data"] as Dictionary<string, object>;
                    Error = "Discord: " + (data != null && data.ContainsKey("message") ? data["message"] : "error");
                }
                else if ((v as string) == "READY") ready.Set();
            }
        }
        catch (Exception) { }   // the pipe closed; the worker reconnects
        Alive = false;
        ready.Set();
    }

    public void Dispose() { Alive = false; pipe.Dispose(); }
}
