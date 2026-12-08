using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;

namespace TestCapture;

public class MainForm : Form
{
	[DllImport("user32.dll")]
	private static extern IntPtr GetForegroundWindow();

	[DllImport("dwmapi.dll")]
	private static extern int DwmGetWindowAttribute(IntPtr hwnd, int dwAttribute, out RECT pvAttribute, int cbAttribute);

	[StructLayout(LayoutKind.Sequential)]
	private struct RECT { public int Left, Top, Right, Bottom; }

	private const int DWMWA_EXTENDED_FRAME_BOUNDS = 9;

	private GlobalHotkey _captureHotkey;
	private GlobalHotkey _delayHotkey;
	private ScreenshotService _service;
	private FloatingToolbar _toolbar;
	private string _retakeTargetFile = null;

	private TextBox _testCaseBox;
	private TextBox _testerBox;
	private Button _startBtn;
	private Button _resumeBtn;
	private Button _stopBtn;
	private Button _htmlBtn;
	private Button _excelBtn;
	private Button _openFolderBtn;
	private Label _statusLabel;
	private TextBox _outputPathBox;
	private Button _browseBtn;

	public MainForm()
	{
		Text = "Test Capture";
		Width = 500;
		Height = 380;
		StartPosition = FormStartPosition.CenterScreen;
		FormBorderStyle = FormBorderStyle.FixedSingle;
		MaximizeBox = false;

		int y = 20;
		Controls.Add(new Label { Left = 20, Top = y + 3, Width = 100, Text = "Test Name:" });
		_testCaseBox = new TextBox { Left = 120, Top = y, Width = 290, Text = "TS1" };
		Controls.Add(_testCaseBox);

		y += 35;
		Controls.Add(new Label { Left = 20, Top = y + 3, Width = 80, Text = "Tester:" });
		_testerBox = new TextBox { Left = 120, Top = y, Width = 290, Text = "" };
		Controls.Add(_testerBox);

		y += 35;
		Controls.Add(new Label { Left = 20, Top = y + 3, Width = 80, Text = "Save To:" });
		_outputPathBox = new TextBox { Left = 120, Top = y, Width = 250, Text = "" };
		Controls.Add(_outputPathBox);

		_browseBtn = new Button { Left = 365, Top = y - 1, Width = 45, Height = 25, Text = "..." };
		_browseBtn.Click += (s, e) =>
		{
			using var dialog = new FolderBrowserDialog();
			dialog.SelectedPath = _outputPathBox.Text;
			if (dialog.ShowDialog() != DialogResult.OK) return;

			string newPath = dialog.SelectedPath;

			if (_service != null && Directory.Exists(_service.OutputFolder))
			{
				string currentFolder = _service.OutputFolder;
				string folderName = Path.GetFileName(currentFolder);
				string destination = Path.Combine(newPath, folderName);

				if (currentFolder != destination)
				{
					var result = MessageBox.Show(
						$"Move current session folder to new location?\n\nFrom:\n{currentFolder}\n\nTo:\n{destination}",
						"Move Session Folder",
						MessageBoxButtons.YesNoCancel,
						MessageBoxIcon.Question);

					if (result == DialogResult.Yes)
					{
						try
						{
							if (Directory.Exists(destination))
							{
								MessageBox.Show("Destination folder already exists.\nPlease choose a different path.",
									"Error", MessageBoxButtons.OK, MessageBoxIcon.Warning);
								return;
							}

							CleanupSession();
							Directory.Move(currentFolder, destination);

							_service = new ScreenshotService(destination);
							_captureHotkey = new GlobalHotkey(Handle, Keys.F8, 9000);
							_delayHotkey = new GlobalHotkey(Handle, Keys.F9, 9001);
							_toolbar = new FloatingToolbar(this);
							_toolbar.Show();

							_startBtn.Enabled = false;
							_resumeBtn.Enabled = false;
							_stopBtn.Enabled = true;

							_outputPathBox.Text = newPath;
							UpdateStatus($"✅ Moved to:\n{destination}");
							return;
						}
						catch (IOException ex)
						{
							MessageBox.Show($"Failed to move folder:\n{ex.Message}",
								"Error", MessageBoxButtons.OK, MessageBoxIcon.Error);

							_service = new ScreenshotService(currentFolder);
							_captureHotkey = new GlobalHotkey(Handle, Keys.F8, 9000);
							_delayHotkey = new GlobalHotkey(Handle, Keys.F9, 9001);
							_toolbar = new FloatingToolbar(this);
							_toolbar.Show();

							_startBtn.Enabled = false;
							_resumeBtn.Enabled = false;
							_stopBtn.Enabled = true;
							return;
						}
					}
					else if (result == DialogResult.Cancel)
					{
						return;
					}
				}
			}

			_outputPathBox.Text = newPath;
		};
		Controls.Add(_browseBtn);

		y += 35;
		_startBtn = new Button
		{
			Left = 20,
			Top = y,
			Width = 90,
			Height = 32,
			Text = "▶ Start"
		};
		_startBtn.Click += StartSession;
		Controls.Add(_startBtn);

		_stopBtn = new Button
		{
			Left = 115,
			Top = y,
			Width = 80,
			Height = 32,
			Text = "⏹ Stop",
			Enabled = false
		};
		_stopBtn.Click += StopSession;
		Controls.Add(_stopBtn);

		_resumeBtn = new Button
		{
			Left = 200,
			Top = y,
			Width = 50,
			Height = 32,
			Text = "🔄"
		};
		_resumeBtn.Click += ResumeSession;
		Controls.Add(_resumeBtn);

		_openFolderBtn = new Button
		{
			Left = 255,
			Top = y,
			Width = 50,
			Height = 32,
			Text = "📂"
		};
		_openFolderBtn.Click += (s, e) =>
		{
			if (!ValidateSession()) return;
			Process.Start("explorer.exe", _service.OutputFolder);
		};
		Controls.Add(_openFolderBtn);

		var manageBtn = new Button
		{
			Left = 310,
			Top = y,
			Width = 50,
			Height = 32,
			Text = "🗑️"
		};
		manageBtn.Click += (s, e) =>
		{
			if (!ValidateSession()) return;

			using var dlg = new ManageScreenshotsDialog(_service.OutputFolder);
			var result = dlg.ShowDialog();

			if (result == DialogResult.Retry && !string.IsNullOrEmpty(dlg.RetakeFilePath))
			{
				_retakeTargetFile = dlg.RetakeFilePath;
				string fileName = Path.GetFileNameWithoutExtension(_retakeTargetFile);

				if (_toolbar != null && !_toolbar.IsDisposed)
					_toolbar.UpdateStatus($"📷 RETAKE MODE — press F8/F9 to replace:\n{fileName}");

				WindowState = FormWindowState.Minimized;
			}
		};
		Controls.Add(manageBtn);

		var toolTip = new ToolTip();
		toolTip.SetToolTip(_resumeBtn, "Resume existing session folder");
		toolTip.SetToolTip(_openFolderBtn, "Open output folder in Explorer");
		toolTip.SetToolTip(manageBtn, "Manage screenshots (delete, rename, retake)");

		y += 45;
		_htmlBtn = new Button
		{
			Left = 20,
			Top = y,
			Width = 130,
			Height = 32,
			Text = "📄 HTML Report"
		};
		_htmlBtn.Click += (s, e) =>
		{
			if (!ValidateSession()) return;
			ReportGenerator.GenerateHtmlReport(_service.OutputFolder, _testCaseBox.Text);
			UpdateStatus("✅ HTML report generated!");
		};
		Controls.Add(_htmlBtn);

		_excelBtn = new Button
		{
			Left = 160,
			Top = y,
			Width = 130,
			Height = 32,
			Text = "📊 Excel Report"
		};
		_excelBtn.Click += (s, e) =>
		{
			if (!ValidateSession()) return;

			var images = Directory.GetFiles(_service.OutputFolder, "*.png").OrderBy(f => f).ToList();
			var testCases = new List<string>();
			var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
			foreach (var img in images)
			{
				string name = Path.GetFileNameWithoutExtension(img);
				int start = name.IndexOf('[');
				int end = name.IndexOf(']');
				if (start >= 0 && end > start)
				{
					string tc = name.Substring(start + 1, end - start - 1);
					if (seen.Add(tc))
						testCases.Add(tc);
				}
			}

			if (testCases.Count == 0)
			{
				MessageBox.Show("No screenshots found.", "Info", MessageBoxButtons.OK, MessageBoxIcon.Information);
				return;
			}

			using var dialog = new StatusDialog(testCases);
			if (dialog.ShowDialog() == DialogResult.OK)
			{
				string path = ExcelReportGenerator.Generate(
					_service.OutputFolder, dialog.Results, _testCaseBox.Text, _testerBox.Text);
				if (path != null)
					UpdateStatus("✅ Excel saved!");
			}
		};
		Controls.Add(_excelBtn);

		y += 50;
		_statusLabel = new Label
		{
			Left = 20,
			Top = y,
			Width = 450,
			Height = 60,
			Text = "F8 = Capture | F9 = Delayed (3s)\nStart new or Resume existing session."
		};
		Controls.Add(_statusLabel);
	}

	private bool ValidateSession()
	{
		if (_service == null)
		{
			MessageBox.Show("Start a session first.", "Info", MessageBoxButtons.OK, MessageBoxIcon.Information);
			return false;
		}
		if (!Directory.Exists(_service.OutputFolder))
		{
			MessageBox.Show(
				$"Session folder no longer exists:\n{_service.OutputFolder}\n\nPlease Start a new session or Resume an existing folder.",
				"Folder Not Found",
				MessageBoxButtons.OK,
				MessageBoxIcon.Warning);
			CleanupSession();
			_service = null;
			_retakeTargetFile = null;
			_startBtn.Enabled = true;
			_resumeBtn.Enabled = true;
			_stopBtn.Enabled = false;
			UpdateStatus("Session invalid — folder was deleted. Start new or Resume.");
			return false;
		}
		return true;
	}

	private void StartSession(object sender, EventArgs e)
	{
		CleanupSession();
		_service = new ScreenshotService(_testCaseBox.Text, _outputPathBox.Text);
		_captureHotkey = new GlobalHotkey(Handle, Keys.F8, 9000);
		_delayHotkey = new GlobalHotkey(Handle, Keys.F9, 9001);
		_toolbar = new FloatingToolbar(this);
		_toolbar.Show();
		_startBtn.Enabled = false;
		_resumeBtn.Enabled = false;
		_stopBtn.Enabled = true;
		WindowState = FormWindowState.Minimized;
		UpdateStatus($"Session active (new).\n{_service.OutputFolder}");
	}

	private void ResumeSession(object sender, EventArgs e)
	{
		using var dialog = new FolderBrowserDialog();
		dialog.Description = "Select an existing session folder to resume";
		dialog.SelectedPath = _outputPathBox.Text;
		if (dialog.ShowDialog() != DialogResult.OK) return;

		string folder = dialog.SelectedPath;
		var pngs = Directory.GetFiles(folder, "*.png");
		if (pngs.Length == 0)
		{
			var confirm = MessageBox.Show(
				"This folder has no screenshots.\nResume anyway?",
				"Empty Folder", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
			if (confirm != DialogResult.Yes) return;
		}

		CleanupSession();
		_service = new ScreenshotService(folder);
		_captureHotkey = new GlobalHotkey(Handle, Keys.F8, 9000);
		_delayHotkey = new GlobalHotkey(Handle, Keys.F9, 9001);
		_toolbar = new FloatingToolbar(this);
		_toolbar.Show();
		_startBtn.Enabled = false;
		_resumeBtn.Enabled = false;
		_stopBtn.Enabled = true;
		WindowState = FormWindowState.Minimized;
		UpdateStatus($"Session resumed ({pngs.Length} existing).\n{_service.OutputFolder}");
	}

	private void StopSession(object sender, EventArgs e)
	{
		CleanupSession();
		_service = null;
		_retakeTargetFile = null;
		_startBtn.Enabled = true;
		_resumeBtn.Enabled = true;
		_stopBtn.Enabled = false;
		UpdateStatus("Session stopped. Start new or Resume existing.");
	}

	private void CleanupSession()
	{
		_captureHotkey?.Dispose();
		_captureHotkey = null;
		_delayHotkey?.Dispose();
		_delayHotkey = null;
		if (_toolbar != null && !_toolbar.IsDisposed)
			_toolbar.ForceClose();
		_toolbar = null;
	}

	public void CaptureNow(string stepDescription)
	{
		if (_service == null) return;
		string sheet = _toolbar?.CurrentSheet ?? "";
		bool snipMode = _toolbar?.IsSnipMode ?? true;
		if (snipMode) DoSnipCapture(stepDescription, sheet);
		else DoWindowCapture(stepDescription, sheet);
	}

	public void CaptureWithDelay(string stepDescription, int seconds)
	{
		if (_service == null) return;
		string sheet = _toolbar?.CurrentSheet ?? "";
		_toolbar?.UpdateStatus(_retakeTargetFile != null
			? $"⏱️ RETAKE in {seconds}s... open your target now!"
			: $"⏱️ Capturing in {seconds}s... open your dropdown now!");

		var countdown = new System.Windows.Forms.Timer { Interval = 1000 };
		int remaining = seconds;
		countdown.Tick += (s, args) =>
		{
			remaining--;
			if (remaining > 0) { _toolbar?.UpdateStatus($"⏱️ {remaining}s..."); return; }

			countdown.Stop();
			countdown.Dispose();

			int left = SystemInformation.VirtualScreen.Left;
			int top = SystemInformation.VirtualScreen.Top;
			int width = SystemInformation.VirtualScreen.Width;
			int height = SystemInformation.VirtualScreen.Height;

			using var bitmap = new Bitmap(width, height);
			using (var g = Graphics.FromImage(bitmap))
				g.CopyFromScreen(left, top, 0, 0, new Size(width, height));

			var hwnd = GetForegroundWindow();
			if (hwnd != IntPtr.Zero)
			{
				RECT rect;
				if (DwmGetWindowAttribute(hwnd, DWMWA_EXTENDED_FRAME_BOUNDS, out rect, Marshal.SizeOf<RECT>()) == 0)
				{
					int wX = Math.Max(0, rect.Left - left);
					int wY = Math.Max(0, rect.Top - top);
					int wW = Math.Min(rect.Right - rect.Left, width - wX);
					int wH = Math.Min(rect.Bottom - rect.Top, height - wY);
					if (wW > 0 && wH > 0)
					{
						using var cropped = bitmap.Clone(new Rectangle(wX, wY, wW, wH), bitmap.PixelFormat);
						if (_retakeTargetFile != null)
						{
							File.Delete(_retakeTargetFile);
							cropped.Save(_retakeTargetFile, System.Drawing.Imaging.ImageFormat.Png);
							_toolbar?.UpdateStatus($"✅ Retake saved: {Path.GetFileName(_retakeTargetFile)}");
							_retakeTargetFile = null;
						}
						else
						{
							string path = _service.SaveFromImage(cropped, stepDescription, sheet);
							_toolbar?.UpdateStatus($"✅ {Path.GetFileName(path)}");
						}
						_toolbar?.ClearStep();
						return;
					}
				}
			}

			if (_retakeTargetFile != null)
			{
				File.Delete(_retakeTargetFile);
				bitmap.Save(_retakeTargetFile, System.Drawing.Imaging.ImageFormat.Png);
				_toolbar?.UpdateStatus($"✅ Retake saved: {Path.GetFileName(_retakeTargetFile)}");
				_retakeTargetFile = null;
			}
			else
			{
				string fullPath = _service.SaveFromImage(bitmap, stepDescription, sheet);
				_toolbar?.UpdateStatus($"✅ {Path.GetFileName(fullPath)}");
			}
			_toolbar?.ClearStep();
		};
		countdown.Start();
	}

	private void DoSnipCapture(string step, string sheet)
	{
		Clipboard.Clear();
		_service.TriggerSnip();
		_toolbar?.UpdateStatus(_retakeTargetFile != null
			? "✂️ RETAKE: select area to replace..."
			: "✂️ Snipping... select an area");

		var timer = new System.Windows.Forms.Timer { Interval = 300 };
		int elapsed = 0;
		timer.Tick += (s, args) =>
		{
			elapsed += 300;
			if (Clipboard.ContainsImage())
			{
				timer.Stop();
				timer.Dispose();
				var image = Clipboard.GetImage();
				if (image != null)
				{
					if (_retakeTargetFile != null)
					{
						using var bitmap = new Bitmap(image);
						File.Delete(_retakeTargetFile);
						bitmap.Save(_retakeTargetFile, System.Drawing.Imaging.ImageFormat.Png);
						_toolbar?.UpdateStatus($"✅ Retake saved: {Path.GetFileName(_retakeTargetFile)}");
						_retakeTargetFile = null;
					}
					else
					{
						string path = _service.SaveFromImage(image, step, sheet);
						_toolbar?.UpdateStatus($"✅ {Path.GetFileName(path)}");
					}
					_toolbar?.ClearStep();
				}
			}
			else if (elapsed >= 60000)
			{
				timer.Stop();
				timer.Dispose();
				_retakeTargetFile = null;
				_toolbar?.UpdateStatus("❌ Timed out");
			}
		};
		timer.Start();
	}

	private void DoWindowCapture(string step, string sheet)
	{
		_toolbar?.Hide();
		var timer = new System.Windows.Forms.Timer { Interval = 300 };
		timer.Tick += (s, args) =>
		{
			timer.Stop();
			timer.Dispose();
			if (_retakeTargetFile != null)
			{
				string tempPath = _service.CaptureActiveWindow(step, sheet);
				_toolbar?.Show();
				if (tempPath != null)
				{
					File.Delete(_retakeTargetFile);
					File.Move(tempPath, _retakeTargetFile);
					_toolbar?.UpdateStatus($"✅ Retake saved: {Path.GetFileName(_retakeTargetFile)}");
				}
				else
				{
					_toolbar?.UpdateStatus("❌ Failed to capture window");
				}
				_retakeTargetFile = null;
			}
			else
			{
				string path = _service.CaptureActiveWindow(step, sheet);
				_toolbar?.Show();
				if (path != null) _toolbar?.UpdateStatus($"✅ {Path.GetFileName(path)}");
				else _toolbar?.UpdateStatus("❌ Failed to capture window");
			}
			_toolbar?.ClearStep();
		};
		timer.Start();
	}

	protected override void WndProc(ref Message m)
	{
		if (m.Msg == GlobalHotkey.WM_HOTKEY && _service != null)
		{
			int id = m.WParam.ToInt32();
			if (id == 9000)
			{
				string step = _toolbar?.CurrentStep ?? "";
				string sheet = _toolbar?.CurrentSheet ?? "";
				bool snipMode = _toolbar?.IsSnipMode ?? true;
				if (snipMode) DoSnipCapture(step, sheet);
				else DoWindowCapture(step, sheet);
			}
			else if (id == 9001)
			{
				string step = _toolbar?.CurrentStep ?? "";
				CaptureWithDelay(step, 3);
			}
		}
		base.WndProc(ref m);
	}

	protected override void OnFormClosed(FormClosedEventArgs e)
	{
		CleanupSession();
		base.OnFormClosed(e);
	}

	private void UpdateStatus(string msg)
	{
		_statusLabel.Text = msg;
		if (_toolbar != null && !_toolbar.IsDisposed)
			_toolbar.UpdateStatus(msg);
	}
}