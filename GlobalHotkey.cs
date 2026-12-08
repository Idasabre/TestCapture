using System.Runtime.InteropServices;

namespace TestCapture;

public class GlobalHotkey : IDisposable
{
    [DllImport("user32.dll")]
    private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

    [DllImport("user32.dll")]
    private static extern bool UnregisterHotKey(IntPtr hWnd, int id);

    public const int WM_HOTKEY = 0x0312;

    private readonly int _id;
    private readonly IntPtr _handle;

    public GlobalHotkey(IntPtr windowHandle, Keys key, int id, uint modifiers = 0)
    {
        _handle = windowHandle;
        _id = id;
        RegisterHotKey(_handle, _id, modifiers, (uint)key);
    }

    public void Dispose()
    {
        UnregisterHotKey(_handle, _id);
    }
}