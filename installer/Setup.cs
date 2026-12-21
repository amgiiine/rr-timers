// RR Timers setup stub, built by installer\make-setup.ps1 with the in-box csc.
// It carries RRTimers.exe + GUIDE.md as embedded resources and, when run:
// closes a running copy, installs both to %LOCALAPPDATA%\RRTimers, adds a
// desktop shortcut (respecting OneDrive folder redirection) and starts the app.
// No admin rights, no network. Uninstall = delete the folder and the shortcut.
//
//   --selftest <dir>   extract the payload to <dir> and check it (no install).
using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;

static class Setup
{
    [STAThread]
    static int Main(string[] args)
    {
        try
        {
            if (args.Length == 2 && args[0] == "--selftest") return Selftest(args[1]);
            Run();
            return 0;
        }
        catch (Exception ex)
        {
            MessageBox.Show("RR Timers install failed:\r\n" + ex.Message, "RR Timers",
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return 1;
        }
    }

    static void Run()
    {
        string dest = Path.Combine(Environment.GetFolderPath(
            Environment.SpecialFolder.LocalApplicationData), "RRTimers");
        Directory.CreateDirectory(dest);

        // An upgrade over a running copy: close it (its state is saved on disk),
        // then wait for the exe to unlock.
        foreach (Process p in Process.GetProcessesByName("RRTimers"))
        {
            try { p.Kill(); } catch { }
        }
        string destExe = Path.Combine(dest, "RRTimers.exe");
        for (int i = 0; i < 20; i++)
        {
            try
            {
                using (FileStream probe = File.Open(destExe, FileMode.OpenOrCreate,
                    FileAccess.Write, FileShare.None)) { }
                break;
            }
            catch (IOException) { Thread.Sleep(250); }
        }

        Extract("app.exe", destExe);
        Extract("GUIDE.md", Path.Combine(dest, "GUIDE.md"));

        // Desktop shortcut via WScript.Shell (resolves the real Desktop folder).
        string lnkPath = Path.Combine(Environment.GetFolderPath(
            Environment.SpecialFolder.DesktopDirectory), "RR Timers.lnk");
        object shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
        object lnk = shell.GetType().InvokeMember("CreateShortcut",
            BindingFlags.InvokeMethod, null, shell, new object[] { lnkPath });
        SetProp(lnk, "TargetPath", destExe);
        SetProp(lnk, "WorkingDirectory", dest);
        SetProp(lnk, "IconLocation", destExe + ",0");
        SetProp(lnk, "Description", "RR Timers station timers");
        lnk.GetType().InvokeMember("Save", BindingFlags.InvokeMethod, null, lnk, null);

        Process.Start(destExe);
        MessageBox.Show("RR Timers installed to:\r\n" + dest +
            "\r\n\r\nShortcut \"RR Timers\" is on your desktop. Uninstall = delete the folder and the shortcut.",
            "RR Timers installed", MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    static void SetProp(object obj, string name, object value)
    {
        obj.GetType().InvokeMember(name, BindingFlags.SetProperty, null, obj, new object[] { value });
    }

    static void Extract(string resourceName, string destPath)
    {
        using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream(resourceName))
        {
            if (s == null) throw new Exception("missing embedded resource: " + resourceName);
            using (FileStream f = File.Create(destPath))
            {
                byte[] buf = new byte[65536];
                int n;
                while ((n = s.Read(buf, 0, buf.Length)) > 0) f.Write(buf, 0, n);
            }
        }
    }

    static int Selftest(string dir)
    {
        Directory.CreateDirectory(dir);
        string exe = Path.Combine(dir, "RRTimers.exe");
        string md = Path.Combine(dir, "GUIDE.md");
        Extract("app.exe", exe);
        Extract("GUIDE.md", md);
        string verdict;
        if (!File.Exists(exe) || !File.Exists(md)) verdict = "SETUP SELFTEST FAIL: files missing";
        else
        {
            byte[] head = new byte[2];
            using (FileStream f = File.OpenRead(exe)) { f.Read(head, 0, 2); }
            if (head[0] != (byte)'M' || head[1] != (byte)'Z')
                verdict = "SETUP SELFTEST FAIL: exe payload is not a PE";
            else
                verdict = "SETUP SELFTEST OK  exe=" + new FileInfo(exe).Length +
                          "B guide=" + new FileInfo(md).Length + "B";
        }
        Console.WriteLine(verdict);
        File.WriteAllText(Path.Combine(dir, "setup_selftest.txt"), verdict + "\r\n");
        return verdict.StartsWith("SETUP SELFTEST OK") ? 0 : 1;
    }
}
