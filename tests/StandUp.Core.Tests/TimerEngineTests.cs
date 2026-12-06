using Microsoft.Extensions.Time.Testing;
using StandUp.Core.Engine;
using Xunit;

namespace StandUp.Core.Tests;

public sealed class TimerEngineTests
{
    private static readonly TimeSpan Interval = TimeSpan.FromHours(1);
    private static readonly TimeSpan BreakLength = TimeSpan.FromMinutes(5);
    private readonly FakeTimeProvider clock = new();

    [Fact]
    public void DeadlinesAlternateWorkAndBreak()
    {
        using var engine = Start();
        var starts = new List<TimeSpan>();
        var ends = new List<TimeSpan>();
        engine.BreakStarted += (_, e) => starts.Add(e.Lateness);
        engine.BreakEnded += (_, e) => ends.Add(e.Lateness);

        clock.Advance(Interval);
        Assert.Equal(Phase.Break, engine.Snapshot.Phase);
        Assert.Equal(clock.GetUtcNow() + BreakLength, engine.Snapshot.EndsAtUtc);
        Assert.Equal(TimeSpan.Zero, Assert.Single(starts));

        clock.Advance(BreakLength);
        Assert.Equal(Phase.Working, engine.Snapshot.Phase);
        Assert.Equal(clock.GetUtcNow() + Interval, engine.Snapshot.EndsAtUtc);
        Assert.Equal(1, engine.Snapshot.CompletedBreaks);
        Assert.Equal(TimeSpan.Zero, Assert.Single(ends));
    }

    [Theory]
    [InlineData(false, 20, 40)]
    [InlineData(true, 2, 3)]
    public void PauseFreezesEitherPhase(bool duringBreak, int elapsedMinutes, int remainingMinutes)
    {
        using var engine = Start();
        if (duringBreak)
        {
            engine.StartBreakNow();
        }

        var alerts = 0;
        engine.BreakStarted += (_, _) => alerts++;
        engine.BreakEnded += (_, _) => alerts++;
        clock.Advance(TimeSpan.FromMinutes(elapsedMinutes));
        engine.Pause();
        var paused = engine.Snapshot;

        Assert.True(paused.IsPaused);
        Assert.Null(paused.EndsAtUtc);
        Assert.Equal(TimeSpan.FromMinutes(remainingMinutes), paused.Remaining);
        clock.Advance(TimeSpan.FromHours(3));
        Assert.Equal(paused, engine.Snapshot);
        Assert.Equal(0, alerts);

        engine.Resume();
        Assert.False(engine.Snapshot.IsPaused);
        Assert.Equal(paused.Phase, engine.Snapshot.Phase);
        Assert.Equal(clock.GetUtcNow() + paused.Remaining, engine.Snapshot.EndsAtUtc);
        clock.Advance(paused.Remaining);
        Assert.Equal(1, alerts);
    }

    [Fact]
    public void ManualBreakStartsImmediatelyAndSkipIsSilent()
    {
        using var engine = Start();
        var starts = new List<TimeSpan>();
        var ends = 0;
        engine.BreakStarted += (_, e) => starts.Add(e.Lateness);
        engine.BreakEnded += (_, _) => ends++;

        engine.StartBreakNow();
        Assert.Equal(Phase.Break, engine.Snapshot.Phase);
        Assert.Equal(BreakLength, engine.Snapshot.Remaining);
        Assert.Equal(TimeSpan.Zero, Assert.Single(starts));

        engine.Pause();
        engine.SkipBreak();
        Assert.Equal(Phase.Working, engine.Snapshot.Phase);
        Assert.False(engine.Snapshot.IsPaused);
        Assert.Equal(Interval, engine.Snapshot.Remaining);
        Assert.Equal(0, engine.Snapshot.CompletedBreaks);
        Assert.Equal(0, ends);
    }

    [Fact]
    public void RestartClearsPauseAndRestartsWork()
    {
        using var engine = Start();
        engine.StartBreakNow();
        engine.Pause();

        engine.Restart();

        Assert.Equal(Phase.Working, engine.Snapshot.Phase);
        Assert.False(engine.Snapshot.IsPaused);
        Assert.Equal(clock.GetUtcNow() + Interval, engine.Snapshot.EndsAtUtc);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ApplyingTimingRestartsWorkAndPreservesPause(bool paused)
    {
        using var engine = Start();
        engine.StartBreakNow();
        if (paused)
        {
            engine.Pause();
        }

        var updated = new EngineTiming(TimeSpan.FromMinutes(45), TimeSpan.FromMinutes(10));
        engine.ApplyTiming(updated);

        Assert.Equal(Phase.Working, engine.Snapshot.Phase);
        Assert.Equal(paused, engine.Snapshot.IsPaused);
        Assert.Equal(updated.Interval, engine.Snapshot.Remaining);
        Assert.Equal(paused ? null : clock.GetUtcNow() + updated.Interval, engine.Snapshot.EndsAtUtc);
        if (paused)
        {
            engine.Resume();
        }

        clock.Advance(updated.Interval);
        Assert.Equal(Phase.Break, engine.Snapshot.Phase);
        Assert.Equal(updated.Break, engine.Snapshot.Remaining);
    }

    [Fact]
    public void ExtendingABreakAddsTwoMinutesWithoutAffectingTheNextBreak()
    {
        using var engine = Start();
        engine.AddTwoMinutesToBreak();
        Assert.Equal(Interval, engine.Snapshot.Remaining);
        engine.StartBreakNow();
        clock.Advance(TimeSpan.FromMinutes(1));

        engine.AddTwoMinutesToBreak();
        Assert.Equal(TimeSpan.FromMinutes(6), engine.Snapshot.Remaining);
        Assert.Equal(TimeSpan.FromMinutes(7), engine.Snapshot.PhaseLength);
        clock.Advance(TimeSpan.FromMinutes(4));
        Assert.Equal(Phase.Break, engine.Snapshot.Phase);
        engine.SkipBreak();
        Assert.Equal(Interval, engine.Snapshot.Remaining);
        engine.StartBreakNow();
        Assert.Equal(BreakLength, engine.Snapshot.Remaining);
    }

    [Fact]
    public void NewBreakLengthLeavesTheActiveBreakUntouched()
    {
        using var engine = Start();
        engine.StartBreakNow();
        engine.Pause();
        var activeBreak = engine.Snapshot;
        var nextLength = TimeSpan.FromMinutes(10);

        engine.UpdateBreakLength(nextLength);

        Assert.Equal(activeBreak, engine.Snapshot);
        engine.Resume();
        clock.Advance(BreakLength);
        Assert.Equal(Phase.Working, engine.Snapshot.Phase);
        clock.Advance(Interval);
        Assert.Equal(nextLength, engine.Snapshot.Remaining);
    }

    [Fact]
    public void EarlyCallbackRearmsForTheUtcDeadline()
    {
        using var engine = Start();
        var previousDeadline = engine.Snapshot.EndsAtUtc;
        clock.AdjustTime(clock.GetUtcNow().AddMinutes(-10));

        clock.Advance(Interval);

        Assert.Equal(Phase.Working, engine.Snapshot.Phase);
        Assert.Equal(previousDeadline, engine.Snapshot.EndsAtUtc);
        Assert.Equal(TimeSpan.FromMinutes(10), engine.Snapshot.Remaining);
        clock.Advance(TimeSpan.FromMinutes(10));
        Assert.Equal(Phase.Break, engine.Snapshot.Phase);
    }

    [Fact]
    public void ResumingSystemReportsLatenessOnlyOnce()
    {
        using var engine = Start();
        var alerts = new List<TimeSpan>();
        engine.BreakStarted += (_, e) => alerts.Add(e.Lateness);
        clock.AdjustTime(clock.GetUtcNow().AddHours(2));

        engine.NotifySystemResumed();
        engine.NotifySystemResumed();

        Assert.Equal(Interval, Assert.Single(alerts));
        Assert.Equal(Phase.Break, engine.Snapshot.Phase);
        Assert.Equal(BreakLength, engine.Snapshot.Remaining);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public void LongAwayPeriodResetsWorkSilently(bool duringBreak, bool overdue)
    {
        using var engine = Start();
        if (duringBreak)
        {
            engine.StartBreakNow();
        }

        var alerts = 0;
        engine.BreakStarted += (_, _) => alerts++;
        engine.BreakEnded += (_, _) => alerts++;
        if (overdue)
        {
            clock.AdjustTime(engine.Snapshot.EndsAtUtc!.Value.AddSeconds(1));
        }

        engine.NotifyAway(BreakLength);

        Assert.Equal(Phase.Working, engine.Snapshot.Phase);
        Assert.Equal(Interval, engine.Snapshot.Remaining);
        Assert.Equal(0, alerts);
    }

    [Fact]
    public void ShortAwayPeriodProcessesOverdueWorkNormally()
    {
        using var engine = Start();
        var alerts = new List<TimeSpan>();
        engine.BreakStarted += (_, e) => alerts.Add(e.Lateness);
        clock.AdjustTime(clock.GetUtcNow() + Interval + TimeSpan.FromSeconds(30));

        engine.NotifyAway(TimeSpan.FromMinutes(2));

        Assert.Equal(TimeSpan.FromSeconds(30), Assert.Single(alerts));
        Assert.Equal(Phase.Break, engine.Snapshot.Phase);
    }

    [Fact]
    public void LateBreakEndReportsLatenessForAlertFiltering()
    {
        using var engine = Start();
        engine.StartBreakNow();
        var alerts = new List<TimeSpan>();
        engine.BreakEnded += (_, e) => alerts.Add(e.Lateness);
        clock.AdjustTime(clock.GetUtcNow() + BreakLength + TimeSpan.FromSeconds(11));

        engine.NotifySystemResumed();

        Assert.Equal(TimeSpan.FromSeconds(11), Assert.Single(alerts));
        Assert.Equal(1, engine.Snapshot.CompletedBreaks);
    }

    [Fact]
    public void ConcurrentCommandsPreserveSnapshotInvariants()
    {
        using var engine = Start();
        Parallel.For(0, 4, worker =>
        {
            var random = new Random(worker);
            for (int i = 0; i < 250; i++)
            {
                switch (random.Next(6))
                {
                    case 0: engine.Pause(); break;
                    case 1: engine.Resume(); break;
                    case 2: engine.TogglePause(); break;
                    case 3: engine.Restart(); break;
                    case 4: engine.StartBreakNow(); break;
                    case 5: engine.SkipBreak(); break;
                }

                var snapshot = engine.Snapshot;
                Assert.Equal(snapshot.IsPaused, snapshot.EndsAtUtc is null);
                Assert.InRange(snapshot.Remaining, TimeSpan.Zero, snapshot.PhaseLength);
            }
        });

        engine.Restart();
        clock.Advance(Interval);
        Assert.Equal(Phase.Break, engine.Snapshot.Phase);
    }

    private TimerEngine Start()
    {
        var engine = new TimerEngine(clock, new EngineTiming(Interval, BreakLength));
        engine.Start();
        return engine;
    }
}
