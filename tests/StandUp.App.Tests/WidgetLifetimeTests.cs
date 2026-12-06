using StandUp.App.Platform;
using StandUp.App.Ui;
using StandUp.Core.Engine;
using StandUp.Core.Settings;
using Xunit;

namespace StandUp.App.Tests;

[Collection("Windows forms")]
public sealed class WidgetLifetimeTests
{
    [Fact]
    public async Task RepaintsWhileVisibleAndStopsWhileHiddenOrMinimized()
    {
        var result = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var thread = new Thread(() => TestWindow(result)) { IsBackground = true };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        await result.Task.WaitAsync(TimeSpan.FromSeconds(15));
    }

    private static void TestWindow(TaskCompletionSource result)
    {
        try
        {
            var clock = new CountingClock();
            var duration = TimeSpan.FromHours(1);
            var snapshot = new TimerSnapshot(Phase.Working, false, clock.GetUtcNow() + duration, duration, duration, 0);
            using var widget = new WidgetForm(snapshot, new AppSettings { Theme = ThemeMode.Light, AlwaysOnTop = false },
                clock, new Log(Path.Combine(Path.GetTempPath(), "StandUp-widget-test.log"), clock));
            using var context = new ApplicationContext(widget);
            widget.Shown += async (_, _) =>
            {
                try
                {
                    var reads = clock.Reads;
                    await Task.Delay(1300);
                    Assert.True(clock.Reads > reads);

                    widget.WindowState = FormWindowState.Minimized;
                    reads = clock.Reads;
                    await Task.Delay(1300);
                    Assert.Equal(reads, clock.Reads);

                    widget.WindowState = FormWindowState.Normal;
                    widget.Hide();
                    reads = clock.Reads;
                    await Task.Delay(1300);
                    Assert.Equal(reads, clock.Reads);
                    result.SetResult();
                }
                catch (Exception ex)
                {
                    result.TrySetException(ex);
                }
                finally
                {
                    context.ExitThread();
                }
            };

            Application.Run(context);
        }
        catch (Exception ex)
        {
            result.TrySetException(ex);
        }
    }

    private sealed class CountingClock : TimeProvider
    {
        internal int Reads { get; private set; }

        public override DateTimeOffset GetUtcNow()
        {
            Reads++;
            return System.GetUtcNow();
        }
    }
}
