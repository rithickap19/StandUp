namespace StandUp.App;

internal sealed class TrayApplicationContext : ApplicationContext
{
    private readonly ContextMenuStrip menu = new();
    private readonly NotifyIcon icon;

    public TrayApplicationContext()
    {
        menu.Items.Add("Quit", image: null, (_, _) => ExitThread());
        icon = new NotifyIcon
        {
            Icon = SystemIcons.Application,
            Text = Application.ProductName,
            ContextMenuStrip = menu,
            Visible = true,
        };
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            icon.Visible = false;
            icon.Dispose();
            menu.Dispose();
        }

        base.Dispose(disposing);
    }
}
