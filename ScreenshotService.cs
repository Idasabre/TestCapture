using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace TestCapture;

public class ScreenshotService
{
    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll")]
    private static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);

    [DllImport("dwmapi.dll")]
    private static extern int DwmGetWindowAttribute(IntPtr hwnd, int dwAttribute, out RECT pvAttribute, int cbAttribute);

    [DllImport("user32.dll")]
    private static extern void keybd_event(byte bVk, byte bScan, uint dwFlags, UIntPtr dwExtraInfo);

    [StructLayout(LayoutKind.Sequential)]
    private struct RECT
    {
        public int Left, Top, Right, Bottom;
    }

    private const int DWMWA_EXTENDED_FRAME_BOUNDS = 9;

    private const byte VK_LWIN = 0x5B;
    private const byte VK_SHIFT = 0x10;
    private const byte VK_S = 0x53;
    private const uint KEYEVENTF_KEYDOWN = 0x0000;
    private const uint KEYEVENTF_KEYUP = 0x0002;

    private int _counter;
    private readonly string _outputFolder;

    public string OutputFolder => _outputFolder;

    /// <summary>
    /// Creates a NEW session folder
    /// </summary>
    public ScreenshotService(string testScenarioName, string basePath)
    {
        if (string.IsNullOrWhiteSpace(basePath))
            basePath = AppDomain.CurrentDomain.BaseDirectory;

        _outputFolder = Path.Combine(basePath, $"{testScenarioName}_{DateTime.Now:yyyyMMdd}_{DateTime.Now:HHmmss}");
        Directory.CreateDirectory(_outputFolder);
        _counter = 0;
    }

    /// <summary>
    /// Resumes an EXISTING session folder — picks up counter from last file
    /// </summary>
    public ScreenshotService(string existingFolder)
    {
        _outputFolder = existingFolder;
        _counter = GetNextCounter(existingFolder);
    }

    private static int GetNextCounter(string folder)
    {
        var files = Directory.GetFiles(folder, "*.png").OrderBy(f => f).ToList();
        if (files.Count == 0) return 0;

        string lastFile = Path.GetFileNameWithoutExtension(files.Last());
        int underscoreIdx = lastFile.IndexOf('_');
        if (underscoreIdx > 0 && int.TryParse(lastFile.Substring(0, underscoreIdx), out int lastCounter))
            return lastCounter + 1;

        return files.Count;
    }

    public void TriggerSnip()
    {
        keybd_event(VK_LWIN, 0, KEYEVENTF_KEYDOWN, UIntPtr.Zero);
        keybd_event(VK_SHIFT, 0, KEYEVENTF_KEYDOWN, UIntPtr.Zero);
        keybd_event(VK_S, 0, KEYEVENTF_KEYDOWN, UIntPtr.Zero);

        keybd_event(VK_S, 0, KEYEVENTF_KEYUP, UIntPtr.Zero);
        keybd_event(VK_SHIFT, 0, KEYEVENTF_KEYUP, UIntPtr.Zero);
        keybd_event(VK_LWIN, 0, KEYEVENTF_KEYUP, UIntPtr.Zero);
    }

    public string SaveFromImage(Image image, string stepDescription, string sheetName = "")
    {
        // Copy into a fresh 32bppArgb bitmap to avoid palette/format issues
        using var bitmap = new Bitmap(image.Width, image.Height, PixelFormat.Format32bppArgb);
        using (var g = Graphics.FromImage(bitmap))
            g.DrawImage(image, 0, 0, image.Width, image.Height);

        return SaveScreenshot(bitmap, stepDescription, sheetName);
    }

    public string CaptureActiveWindow(string stepDescription = null, string sheetName = "")
    {
        var hwnd = GetForegroundWindow();
        if (hwnd == IntPtr.Zero)
            return null;

        RECT rect;
        int result = DwmGetWindowAttribute(hwnd, DWMWA_EXTENDED_FRAME_BOUNDS,
            out rect, Marshal.SizeOf<RECT>());

        if (result != 0)
            GetWindowRect(hwnd, out rect);

        int width  = rect.Right  - rect.Left;
        int height = rect.Bottom - rect.Top;

        if (width <= 0 || height <= 0)
            return null;

        // Capture into a clean 32bppArgb bitmap
        using var bitmap = new Bitmap(width, height, PixelFormat.Format32bppArgb);
        using (var g = Graphics.FromImage(bitmap))
        {
            g.CopyFromScreen(rect.Left, rect.Top, 0, 0, new Size(width, height));
        }

        // Clone to a completely independent copy before saving —
        // this detaches the bitmap from any GDI+ internal state that
        // causes the "generic error in GDI+" on bitmap.Save()
        using var safeCopy = bitmap.Clone(
            new Rectangle(0, 0, bitmap.Width, bitmap.Height),
            PixelFormat.Format32bppArgb);

        return SaveScreenshot(safeCopy, stepDescription, sheetName);
    }

    private string SaveScreenshot(Bitmap bitmap, string stepDescription, string sheetName)
    {
        string sheet = string.IsNullOrWhiteSpace(sheetName)
            ? "Default" : CleanFileName(sheetName);
        string desc = string.IsNullOrWhiteSpace(stepDescription)
            ? "Step" : CleanFileName(stepDescription);
        string timestamp = DateTime.Now.ToString("HH-mm-ss");

        string fileName = $"{_counter:D3}_[{sheet}]_{desc}_{timestamp}.png";
        string filePath = Path.Combine(_outputFolder, fileName);

        // Ensure folder exists (handles edge cases where folder was deleted mid-session)
        Directory.CreateDirectory(_outputFolder);

        // Save via MemoryStream then write bytes — avoids the GDI+ "generic error
        // in GDI+" (0x80004005) that occurs when saving bitmaps directly to a file
        // path after CopyFromScreen or Clone operations.
        using (var ms = new MemoryStream())
        {
            bitmap.Save(ms, ImageFormat.Png);
            File.WriteAllBytes(filePath, ms.ToArray());
        }

        _counter++;
        return filePath;
    }

    private static string CleanFileName(string name)
    {
        char[] invalid = Path.GetInvalidFileNameChars();
        return string.Join("-", name.Split(invalid, StringSplitOptions.RemoveEmptyEntries)).Trim();
    }
}