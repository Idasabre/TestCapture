using System.Drawing;

namespace TestCapture;

public class FloatingToolbar : Form
{
    private readonly MainForm _mainForm;
    private readonly Label _statusLabel;
    private readonly TextBox _stepBox;
    private readonly TextBox _sheetBox;
    private readonly Button _modeBtn;
    private readonly System.Windows.Forms.Timer _keepAlive;
    private bool _isDragging;
    private Point _dragOffset;
    private bool _snipMode = true;
    private bool _allowClose = false;

    public string CurrentStep => _stepBox.Text;
    public string CurrentSheet => _sheetBox.Text;
    public bool IsSnipMode => _snipMode;

    // Prevents the toolbar from stealing focus when shown or brought to top
    protected override bool ShowWithoutActivation => true;

    public FloatingToolbar(MainForm mainForm)
    {
        _mainForm = mainForm;

        FormBorderStyle = FormBorderStyle.None;
        TopMost = true;
        Width = 640;
        Height = 100;
        BackColor = Color.FromArgb(30, 30, 30);
        Opacity = 0.93;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;
        Location = new Point(Screen.PrimaryScreen.WorkingArea.Width - 650, 10);

        KeyPreview = true;
        KeyDown += (s, e) =>
        {
            if (e.Alt && e.KeyCode == Keys.F4)
                e.Handled = true;
        };

        var sheetLabel = new Label
        {
            Left = 10, Top = 12, Width = 80, Height = 20,
            Text = "Test Case:",
            ForeColor = Color.LightGray,
            Font = new Font("Segoe UI", 8.5f)
        };

        _sheetBox = new TextBox
        {
            Left = 90, Top = 10, Width = 60, Height = 24,
            BackColor = Color.FromArgb(50, 50, 50),
            ForeColor = Color.Yellow,
            Font = new Font("Segoe UI", 9f),
            Text = "TC1"
        };

        _stepBox = new TextBox
        {
            Left = 155, Top = 10, Width = 180, Height = 24,
            BackColor = Color.FromArgb(50, 50, 50),
            ForeColor = Color.White,
            Font = new Font("Segoe UI", 9f),
            PlaceholderText = "Step description..."
        };

        _modeBtn = new Button
        {
            Left = 340, Top = 8, Width = 80, Height = 28,
            Text = "✂️ Snip",
            FlatStyle = FlatStyle.Flat,
            BackColor = Color.FromArgb(80, 80, 80),
            ForeColor = Color.White,
            Font = new Font("Segoe UI", 8.5f, FontStyle.Bold)
        };
        _modeBtn.FlatAppearance.BorderSize = 0;
        _modeBtn.Click += (s, e) => ToggleMode();

        var captureBtn = new Button
        {
            Left = 425, Top = 8, Width = 90, Height = 28,
            Text = "📷 F8",
            FlatStyle = FlatStyle.Flat,
            BackColor = Color.FromArgb(0, 120, 212),
            ForeColor = Color.White,
            Font = new Font("Segoe UI", 9.5f, FontStyle.Bold)
        };
        captureBtn.FlatAppearance.BorderSize = 0;
        captureBtn.Click += (s, e) => _mainForm.CaptureNow(_stepBox.Text);

        var delayBtn = new Button
        {
            Left = 520, Top = 8, Width = 105, Height = 28,
            Text = "⏱️ F9 (3s)",
            FlatStyle = FlatStyle.Flat,
            BackColor = Color.FromArgb(180, 100, 0),
            ForeColor = Color.White,
            Font = new Font("Segoe UI", 8.5f, FontStyle.Bold)
        };
        delayBtn.FlatAppearance.BorderSize = 0;
        delayBtn.Click += (s, e) => _mainForm.CaptureWithDelay(_stepBox.Text, 3);

        _statusLabel = new Label
        {
            Left = 10, Top = 45, Width = 620, Height = 45,
            ForeColor = Color.LightGreen,
            Font = new Font("Segoe UI", 8.5f),
            Text = "Ready — F8: Capture | F9: Delayed (3s) for dropdowns"
        };

        Controls.Add(sheetLabel);
        Controls.Add(_sheetBox);
        Controls.Add(_stepBox);
        Controls.Add(_modeBtn);
        Controls.Add(captureBtn);
        Controls.Add(delayBtn);
        Controls.Add(_statusLabel);

        _statusLabel.MouseDown += OnDragStart;
        _statusLabel.MouseMove += OnDragMove;
        _statusLabel.MouseUp += (s, e) => _isDragging = false;
        MouseDown += OnDragStart;
        MouseMove += OnDragMove;
        MouseUp += (s, e) => _isDragging = false;

        _keepAlive = new System.Windows.Forms.Timer { Interval = 5000 };
        _keepAlive.Tick += (s, e) =>
        {
            if (IsDisposed || Disposing) return;

            // Show() is safe here because ShowWithoutActivation = true
            if (!Visible)
                Show();

            // Only reassign TopMost if it somehow got unset — avoids
            // unnecessary SetWindowPos calls that interrupt typing focus
            if (!TopMost)
                TopMost = true;
        };
        _keepAlive.Start();
    }

    private void ToggleMode()
    {
        _snipMode = !_snipMode;
        if (_snipMode)
        {
            _modeBtn.Text = "✂️ Snip";
            _modeBtn.BackColor = Color.FromArgb(80, 80, 80);
            _statusLabel.Text = "Mode: Snip — F8 opens region selector";
        }
        else
        {
            _modeBtn.Text = "🪟 Window";
            _modeBtn.BackColor = Color.FromArgb(0, 100, 0);
            _statusLabel.Text = "Mode: Window — F8 captures active window";
        }
    }

    private void OnDragStart(object sender, MouseEventArgs e)
    {
        _isDragging = true;
        _dragOffset = e.Location;
    }

    private void OnDragMove(object sender, MouseEventArgs e)
    {
        if (_isDragging)
            Location = new Point(
                Location.X + e.X - _dragOffset.X,
                Location.Y + e.Y - _dragOffset.Y);
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        if (!_allowClose)
        {
            e.Cancel = true;
            return;
        }
        _keepAlive?.Stop();
        _keepAlive?.Dispose();
        base.OnFormClosing(e);
    }

    public void ForceClose()
    {
        _allowClose = true;
        _keepAlive?.Stop();
        _keepAlive?.Dispose();
        if (!IsDisposed && !Disposing)
            Close();
    }

    public void UpdateStatus(string message)
    {
        if (IsDisposed || Disposing) return;
        if (InvokeRequired)
            Invoke(() => _statusLabel.Text = message);
        else
            _statusLabel.Text = message;
    }

    public void ClearStep()
    {
        if (IsDisposed || Disposing) return;
        if (InvokeRequired)
            Invoke(() => _stepBox.Text = "");
        else
            _stepBox.Text = "";
    }
}