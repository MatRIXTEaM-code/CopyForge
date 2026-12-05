using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Win32;

namespace CopyForge.Setup;

/// <summary>
/// CopyForge installer / uninstaller. One small exe that carries CopyForge.exe and cfcopy.exe.
/// Per-user (no administrator prompt): files go to %LOCALAPPDATA%\Programs\CopyForge by default.
///   CopyForgeSetup.exe                  install with the wizard
///   CopyForgeSetup.exe /S [/D=path]     silent install (shortcuts + PATH on, no launch)
///   Uninstall.exe  (or  /uninstall)     remove
/// </summary>
internal static class Program
{
	internal const string UninstallKey = "Software\\Microsoft\\Windows\\CurrentVersion\\Uninstall\\CopyForge";

	internal static string Version => (Assembly.GetExecutingAssembly().GetName().Version ?? new Version(0, 0)).ToString(3);

	[STAThread]
	private static int Main(string[] args)
	{
		ApplicationConfiguration.Initialize();
		bool silent = args.Any((string a) => a.Equals("/S", StringComparison.OrdinalIgnoreCase));
		string dir = args.Select((string a) => a).FirstOrDefault((string a) => a.StartsWith("/D=", StringComparison.OrdinalIgnoreCase))?.Substring(3).Trim('"') ?? "";
		bool uninstall = args.Any((string a) => a.Equals("/uninstall", StringComparison.OrdinalIgnoreCase)) || Path.GetFileNameWithoutExtension(Environment.ProcessPath ?? "").Equals("Uninstall", StringComparison.OrdinalIgnoreCase);
		if (uninstall)
		{
			return Uninstaller.Run(silent);
		}
		if (silent)
		{
			try
			{
				Installer.Install(dir.Length > 0 ? dir : Installer.DefaultDir, desktop: true, startMenu: true, path: true, _ => { });
				return 0;
			}
			catch (Exception ex)
			{
				Console.Error.WriteLine(ex.Message);
				return 1;
			}
		}
		Application.Run(new SetupForm());
		return 0;
	}
}

internal static class Installer
{
	public static string DefaultDir => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "CopyForge");

	private static string StartMenuDir => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), "CopyForge");

	/// <summary>True when a .NET 10 desktop runtime is installed (the exes need it).</summary>
	public static bool HasRuntime()
	{
		try
		{
			foreach (string root in new[] { Environment.GetEnvironmentVariable("ProgramFiles"), Environment.GetEnvironmentVariable("ProgramW6432"), Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Microsoft") })
			{
				if (string.IsNullOrEmpty(root))
				{
					continue;
				}
				string d = Path.Combine(root, "dotnet", "shared", "Microsoft.WindowsDesktop.App");
				if (Directory.Exists(d) && Directory.GetDirectories(d, "10.*").Length > 0)
				{
					return true;
				}
			}
		}
		catch
		{
		}
		return false;
	}

	public static void Install(string dir, bool desktop, bool startMenu, bool path, Action<string> say)
	{
		dir = Path.GetFullPath(dir.Trim().Trim('"'));
		if (dir.Length < 4 || Path.GetPathRoot(dir) == dir)
		{
			throw new InvalidOperationException("Choose a folder, not a drive root.");
		}
		using Stream res = Assembly.GetExecutingAssembly().GetManifestResourceStream("payload.zip") ?? throw new InvalidOperationException("This setup has no files inside it.");
		say("Creating " + dir);
		if (Directory.Exists(dir) && !File.Exists(Path.Combine(dir, "CopyForge.exe")) && Directory.EnumerateFileSystemEntries(dir).Any())
		{
			dir = Path.Combine(dir, "CopyForge");
			say("That folder already has other files; using " + dir);
		}
		Directory.CreateDirectory(dir);
		string full = dir.TrimEnd('\\') + "\\";
		using (ZipArchive zip = new ZipArchive(res, ZipArchiveMode.Read))
		{
			foreach (ZipArchiveEntry e in zip.Entries)
			{
				if (e.FullName.EndsWith('/') || e.FullName.Contains("..") || e.FullName.Contains(':') || e.FullName.StartsWith('/'))
				{
					continue;
				}
				string target = Path.GetFullPath(Path.Combine(dir, e.FullName));
				if (!target.StartsWith(full, StringComparison.OrdinalIgnoreCase))
				{
					throw new InvalidOperationException("Package tries to write outside the install folder.");
				}
				say("Copying " + e.FullName);
				try
				{
					Directory.CreateDirectory(Path.GetDirectoryName(target)!);
					e.ExtractToFile(target, overwrite: true);
				}
				catch (IOException)
				{
					throw new InvalidOperationException("Could not replace " + e.FullName + ". Close CopyForge (also from the tray) and run setup again.");
				}
			}
		}
		string self = Environment.ProcessPath ?? "";
		string uninst = Path.Combine(dir, "Uninstall.exe");
		if (self.Length > 0)
		{
			File.Copy(self, uninst, overwrite: true);
		}
		string exe = Path.Combine(dir, "CopyForge.exe");
		if (startMenu)
		{
			say("Start Menu shortcut");
			Directory.CreateDirectory(StartMenuDir);
			Shortcut(Path.Combine(StartMenuDir, "CopyForge.lnk"), exe, dir);
			Shortcut(Path.Combine(StartMenuDir, "Uninstall CopyForge.lnk"), uninst, dir, "/uninstall");
		}
		if (desktop)
		{
			say("Desktop shortcut");
			Shortcut(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "CopyForge.lnk"), exe, dir);
		}
		if (path)
		{
			say("Adding cfcopy to your PATH");
			AddToPath(dir);
		}
		say("Registering with Add/Remove Programs");
		using (RegistryKey k = Registry.CurrentUser.CreateSubKey(Program.UninstallKey))
		{
			k.SetValue("DisplayName", "CopyForge");
			k.SetValue("DisplayVersion", Program.Version);
			k.SetValue("Publisher", "Andrew Williams");
			k.SetValue("InstallLocation", dir);
			k.SetValue("DisplayIcon", exe);
			k.SetValue("UninstallString", "\"" + uninst + "\" /uninstall");
			k.SetValue("QuietUninstallString", "\"" + uninst + "\" /uninstall /S");
			k.SetValue("NoModify", 1, RegistryValueKind.DWord);
			k.SetValue("NoRepair", 1, RegistryValueKind.DWord);
			long bytes = Directory.GetFiles(dir).Sum((string f) => new FileInfo(f).Length);
			k.SetValue("EstimatedSize", (int)(bytes / 1024), RegistryValueKind.DWord);
		}
		say("Done.");
	}

	private static void Shortcut(string lnk, string target, string workDir, string args = "")
	{
		Type? t = Type.GetTypeFromProgID("WScript.Shell");
		if (t == null)
		{
			return;
		}
		dynamic sh = Activator.CreateInstance(t)!;
		dynamic s = sh.CreateShortcut(lnk);
		s.TargetPath = target;
		s.Arguments = args;
		s.WorkingDirectory = workDir;
		s.IconLocation = target + ",0";
		s.Save();
	}

	internal static void AddToPath(string dir)
	{
		using RegistryKey k = Registry.CurrentUser.OpenSubKey("Environment", writable: true) ?? Registry.CurrentUser.CreateSubKey("Environment");
		string cur = (k.GetValue("Path", "", RegistryValueOptions.DoNotExpandEnvironmentNames) as string) ?? "";
		List<string> parts = cur.Split(';', StringSplitOptions.RemoveEmptyEntries).ToList();
		if (!parts.Any((string p) => p.TrimEnd('\\').Equals(dir.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase)))
		{
			parts.Add(dir);
			k.SetValue("Path", string.Join(';', parts), RegistryValueKind.ExpandString);
			Native.Broadcast();
		}
	}

	internal static void RemoveFromPath(string dir)
	{
		using RegistryKey? k = Registry.CurrentUser.OpenSubKey("Environment", writable: true);
		if (k == null)
		{
			return;
		}
		string cur = (k.GetValue("Path", "", RegistryValueOptions.DoNotExpandEnvironmentNames) as string) ?? "";
		List<string> parts = cur.Split(';', StringSplitOptions.RemoveEmptyEntries).Where((string p) => !p.TrimEnd('\\').Equals(dir.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase)).ToList();
		k.SetValue("Path", string.Join(';', parts), RegistryValueKind.ExpandString);
		Native.Broadcast();
	}

	internal static string StartMenuFolder => StartMenuDir;
}

internal static class Native
{
	[System.Runtime.InteropServices.DllImport("user32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode, SetLastError = true)]
	private static extern IntPtr SendMessageTimeout(IntPtr hWnd, uint msg, UIntPtr wParam, string lParam, uint flags, uint timeout, out UIntPtr result);

	/// <summary>Tells running programs the environment changed so new command prompts see the new PATH.</summary>
	public static void Broadcast()
	{
		try
		{
			SendMessageTimeout(new IntPtr(0xFFFF), 0x1A, UIntPtr.Zero, "Environment", 2, 2000, out _);
		}
		catch
		{
		}
	}
}

internal static class Uninstaller
{
	public static int Run(bool silent)
	{
		string dir = "";
		using (RegistryKey? k = Registry.CurrentUser.OpenSubKey(Program.UninstallKey))
		{
			dir = (k?.GetValue("InstallLocation") as string) ?? "";
		}
		if (dir.Length == 0)
		{
			dir = Path.GetDirectoryName(Environment.ProcessPath ?? "") ?? "";
		}
		if (!File.Exists(Path.Combine(dir, "CopyForge.exe")))
		{
			if (!silent)
			{
				MessageBox.Show("CopyForge does not seem to be installed here.", "CopyForge Setup", MessageBoxButtons.OK, MessageBoxIcon.Information);
			}
			return 1;
		}
		bool wipe = false;
		if (!silent)
		{
			if (MessageBox.Show("Remove CopyForge from this PC?\n\n" + dir, "Uninstall CopyForge", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
			{
				return 0;
			}
			wipe = MessageBox.Show("Also delete your CopyForge settings, presets and history?\n\n(Choose No to keep them in case you reinstall.)", "Uninstall CopyForge", MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) == DialogResult.Yes;
		}
		foreach (Process p in Process.GetProcessesByName("CopyForge"))
		{
			try
			{
				if (string.Equals(Path.GetDirectoryName(p.MainModule?.FileName ?? ""), dir.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase))
				{
					p.CloseMainWindow();
					if (!p.WaitForExit(4000))
					{
						p.Kill();
					}
				}
			}
			catch
			{
			}
		}
		try
		{
			ProcessStartInfo psi = new ProcessStartInfo(Path.Combine(dir, "CopyForge.exe"), "--remove-shell") { UseShellExecute = false, CreateNoWindow = true };
			Process.Start(psi)?.WaitForExit(5000);
		}
		catch
		{
		}
		foreach (string f in new[] { Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "CopyForge.lnk") })
		{
			TryDelete(f);
		}
		try
		{
			if (Directory.Exists(Installer.StartMenuFolder))
			{
				Directory.Delete(Installer.StartMenuFolder, recursive: true);
			}
		}
		catch
		{
		}
		Installer.RemoveFromPath(dir);
		try
		{
			Registry.CurrentUser.DeleteSubKeyTree(Program.UninstallKey, throwOnMissingSubKey: false);
			using RegistryKey? run = Registry.CurrentUser.OpenSubKey("Software\\Microsoft\\Windows\\CurrentVersion\\Run", writable: true);
			run?.DeleteValue("CopyForge", throwOnMissingValue: false);
		}
		catch
		{
		}
		if (wipe)
		{
			try
			{
				string data = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "CopyForge");
				if (Directory.Exists(data))
				{
					Directory.Delete(data, recursive: true);
				}
			}
			catch
			{
			}
		}
		// Remove only the files CopyForge installed (never "everything in the folder"), except this running Uninstall.exe.
		foreach (string name in new[] { "CopyForge.exe", "cfcopy.exe" })
		{
			TryDelete(Path.Combine(dir, name));
		}
		try
		{
			string cmd = "/c ping 127.0.0.1 -n 3 >nul & del /f /q \"" + Path.Combine(dir, "Uninstall.exe") + "\" & rmdir \"" + dir + "\"";
			Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "cmd.exe"), cmd) { UseShellExecute = false, CreateNoWindow = true });
		}
		catch
		{
		}
		if (!silent)
		{
			MessageBox.Show("CopyForge was removed." + (wipe ? "" : "\nYour settings and history were kept."), "Uninstall CopyForge", MessageBoxButtons.OK, MessageBoxIcon.Information);
		}
		return 0;
	}

	private static void TryDelete(string f)
	{
		try
		{
			if (File.Exists(f))
			{
				File.Delete(f);
			}
		}
		catch
		{
		}
	}
}

internal sealed class SetupForm : Form
{
	private readonly TextBox _dir = new TextBox();

	private readonly CheckBox _start = new CheckBox { Text = "Start Menu shortcut", Checked = true, AutoSize = true };

	private readonly CheckBox _desk = new CheckBox { Text = "Desktop shortcut", Checked = true, AutoSize = true };

	private readonly CheckBox _path = new CheckBox { Text = "Add cfcopy (command line) to my PATH", Checked = true, AutoSize = true };

	private readonly CheckBox _run = new CheckBox { Text = "Start CopyForge when finished", Checked = true, AutoSize = true };

	private readonly Label _status = new Label { AutoSize = false };

	private readonly Button _go = new Button { Text = "Install" };

	private readonly Button _cancel = new Button { Text = "Cancel" };

	private readonly Button _browse = new Button { Text = "Browse..." };

	public SetupForm()
	{
		Text = "CopyForge " + Program.Version + " Setup";
		ClientSize = new Size(560, 330);
		FormBorderStyle = FormBorderStyle.FixedDialog;
		MaximizeBox = false;
		StartPosition = FormStartPosition.CenterScreen;
		Font = new Font("Segoe UI", 9.5f);
		try
		{
			Icon = Icon.ExtractAssociatedIcon(Environment.ProcessPath ?? "");
		}
		catch
		{
		}
		Label title = new Label { Text = "CopyForge " + Program.Version, Font = new Font("Segoe UI", 16f, FontStyle.Bold), AutoSize = true, Location = new Point(20, 14) };
		Label sub = new Label { Text = "High-speed file copy, verify and LocalSend. Installs for your user only; no administrator needed.", AutoSize = false, Bounds = new Rectangle(22, 52, 520, 36) };
		Label lbl = new Label { Text = "Install into:", AutoSize = true, Location = new Point(22, 98) };
		_dir.Bounds = new Rectangle(22, 120, 420, 26);
		_dir.Text = Installer.DefaultDir;
		_browse.Bounds = new Rectangle(450, 118, 90, 30);
		_start.Location = new Point(22, 160);
		_desk.Location = new Point(22, 184);
		_path.Location = new Point(22, 208);
		_run.Location = new Point(22, 232);
		_status.Bounds = new Rectangle(22, 262, 520, 22);
		_go.Bounds = new Rectangle(350, 288, 90, 32);
		_cancel.Bounds = new Rectangle(450, 288, 90, 32);
		Controls.AddRange(new Control[] { title, sub, lbl, _dir, _browse, _start, _desk, _path, _run, _status, _go, _cancel });
		AcceptButton = _go;
		CancelButton = _cancel;
		_cancel.Click += delegate { Close(); };
		_browse.Click += delegate
		{
			using FolderBrowserDialog d = new FolderBrowserDialog { Description = "Choose the install folder", UseDescriptionForTitle = true };
			if (d.ShowDialog(this) == DialogResult.OK)
			{
				_dir.Text = Path.Combine(d.SelectedPath, "CopyForge");
			}
		};
		_go.Click += async delegate { await DoInstall(); };
		Shown += delegate
		{
			if (!Installer.HasRuntime())
			{
				_status.Text = "Note: the .NET 10 Desktop Runtime was not found. Install it, or CopyForge will not start.";
				_status.ForeColor = Color.DarkOrange;
			}
		};
	}

	private async Task DoInstall()
	{
		_go.Enabled = false;
		_cancel.Enabled = false;
		string dir = _dir.Text;
		bool desk = _desk.Checked, start = _start.Checked, path = _path.Checked, run = _run.Checked;
		try
		{
			await Task.Run(delegate
			{
				Installer.Install(dir, desk, start, path, (string m) => BeginInvoke(delegate { _status.ForeColor = SystemColors.ControlText; _status.Text = m; }));
			});
			if (!Installer.HasRuntime() && MessageBox.Show("CopyForge is installed, but the .NET 10 Desktop Runtime was not found, so it will not start yet.\n\nOpen the Microsoft download page now?", "CopyForge Setup", MessageBoxButtons.YesNo, MessageBoxIcon.Information) == DialogResult.Yes)
			{
				Process.Start(new ProcessStartInfo("https://dotnet.microsoft.com/download/dotnet/10.0") { UseShellExecute = true });
			}
			else if (run)
			{
				Process.Start(new ProcessStartInfo(Path.Combine(Path.GetFullPath(dir), "CopyForge.exe")) { UseShellExecute = true, WorkingDirectory = Path.GetFullPath(dir) });
			}
			MessageBox.Show("CopyForge is installed.\n\nTo remove it later: Settings > Apps > Installed apps > CopyForge.", "CopyForge Setup", MessageBoxButtons.OK, MessageBoxIcon.Information);
			Close();
		}
		catch (Exception ex)
		{
			_status.ForeColor = Color.Firebrick;
			_status.Text = ex.Message;
			_go.Enabled = true;
			_cancel.Enabled = true;
		}
	}
}
