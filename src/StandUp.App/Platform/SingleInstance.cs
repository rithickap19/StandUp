namespace StandUp.App.Platform;

internal sealed class SingleInstance : NativeWindow, IDisposable
{
    private readonly Mutex mutex;
    private readonly uint showMessage;
    private readonly uint installerCloseMessage;
    private bool disposed;

    private SingleInstance(Mutex mutex, uint showMessage)
    {
        this.mutex = mutex;
        this.showMessage = showMessage;
        installerCloseMessage = NativeMethods.RegisterWindowMessage(Application.ProductName + ".InstallerClose");
        CreateHandle(new CreateParams { Caption = Application.ProductName + " message window" });
    }

    internal event EventHandler? ShowRequested;
    internal event EventHandler? InstallerCloseRequested;

    internal static SingleInstance? TryAcquire()
    {
        var name = Application.ProductName;
        uint message = NativeMethods.RegisterWindowMessage(name + ".Show");
        var mutex = new Mutex(true, name + ".Mutex", out bool first);
        if (!first)
        {
            mutex.Dispose();
            if (message != 0)
            {
                NativeMethods.PostMessage(new nint(0xFFFF), message, 0, 0);
            }

            return null;
        }

        try
        {
            return new SingleInstance(mutex, message);
        }
        catch
        {
            mutex.ReleaseMutex();
            mutex.Dispose();
            throw;
        }
    }

    protected override void WndProc(ref Message m)
    {
        if (showMessage != 0 && m.Msg == showMessage)
        {
            ShowRequested?.Invoke(this, EventArgs.Empty);
        }

        if (installerCloseMessage != 0 && m.Msg == installerCloseMessage)
        {
            InstallerCloseRequested?.Invoke(this, EventArgs.Empty);
        }

        base.WndProc(ref m);
    }

    public void Dispose()
    {
        if (!disposed)
        {
            disposed = true;
            DestroyHandle();
            mutex.ReleaseMutex();
            mutex.Dispose();
        }
    }
}
