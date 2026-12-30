using Focus.Domain.Enums;
using Focus.Domain.Entities;

namespace Focus.Agent.Sync;

internal sealed record SignalSample(DateTimeOffset StartedAt, DateTimeOffset EndedAt,
    string? ProcessName, int Keys, int Clicks, int Switches, double IdleSeconds, VisionSlice? Vision = null,
    TimeSpan? TimeSinceInput = null, string? ForegroundProcess = null,
    string? Website = null, bool? ScreenGaze = null, string? ForegroundWebsite = null, bool SiteKnown = false);

internal interface ISignalSource
{
    void Start();
    SignalSample? Sample();
    void Stop();
}

internal sealed class CaptureBuffer(Guid sessionId, Action<PendingActivity> save, bool camera = false)
{
    private static readonly TimeSpan Interval = TimeSpan.FromSeconds(15);
    private readonly Queue<SignalSample> _pending = new();
    private readonly List<SignalSample> _interval = [];
    private DateTimeOffset? _consentedAt;

    public void Add(SignalSample sample)
    {
        if (_pending.Count >= 256)
            throw new InvalidOperationException("Too many unconfirmed samples. Check clock synchronization.");
        if (sample.EndedAt > sample.StartedAt)
            _pending.Enqueue(sample);
    }

    public void Confirm(Authority authority)
    {
        if (authority.Privacy.Consent(camera) is not { } consent)
        {
            Discard();
            return;
        }

        if (_consentedAt is { } previous && previous != consent)
            Discard();
        _consentedAt = consent;

        if (authority.Session is not { StartedAt: { } start } session ||
            session.Status is SessionStatus.Planned or SessionStatus.Cancelled)
        {
            Discard();
            return;
        }

        var terminal = session.Status == SessionStatus.Completed;
        var bound = session.EndedAt ?? authority.CheckedThrough;
        while (_pending.TryPeek(out var sample))
        {
            if (sample.EndedAt > bound)
                break;
            _pending.Dequeue();
            if (sample.StartedAt < start || sample.StartedAt < consent || session.Pauses.Any(pause =>
                    sample.EndedAt > pause.StartedAt && (pause.EndedAt is null || sample.StartedAt < pause.EndedAt)))
            {
                Flush();
                continue;
            }

            if (_interval.Count > 0 && _interval[^1].EndedAt != sample.StartedAt)
                Flush();

            // Never attribute time from a different site or application to the dominant process.
            if (!camera && _interval.Count > 0 && (_interval[0].ProcessName != sample.ProcessName ||
                _interval[0].Website != sample.Website || _interval[0].ScreenGaze.HasValue != sample.ScreenGaze.HasValue))
                Flush();

            _interval.Add(sample);
            if (sample.EndedAt - _interval[0].StartedAt >= Interval)
                Flush();
        }

        if (terminal || session.Status != SessionStatus.Active)
        {
            _pending.Clear();
            Flush();
        }
    }

    public void Suspend()
    {
        _pending.Clear();
        Flush();
    }

    public void FlushConfirmed() => Flush();

    public void Discard()
    {
        _pending.Clear();
        _interval.Clear();
        _consentedAt = null;
    }

    private void Flush()
    {
        if (_interval.Count == 0)
            return;

        var start = _interval[0].StartedAt;
        var end = _interval[^1].EndedAt;
        if (camera)
        {
            var slices = _interval.Select(x => x.Vision ?? default).ToArray();
            var present = Milliseconds(slices.Sum(x => x.PresentTicks));
            var absent = Milliseconds(slices.Sum(x => x.NotDetectedTicks));
            var duration = Milliseconds((end - start).Ticks);
            if (duration > 0)
                save(new PendingActivity(sessionId, new Activity(Guid.NewGuid(), start, end, null, 0, 0, 0, 0,
                    new VisionAggregate(present, absent, duration - present - absent,
                        Milliseconds(slices.Sum(x => x.FacingTicks)), Milliseconds(slices.Sum(x => x.AwayTicks)),
                        slices.Sum(x => x.ValidSamples)))));
            _interval.Clear();
            return;
        }
        var first = _interval[0];
        var gaze = first.ScreenGaze is null ? (int?)null : Milliseconds(_interval
            .Where(x => x.ScreenGaze == true).Sum(x => (x.EndedAt - x.StartedAt).Ticks));
        save(new PendingActivity(sessionId, new Activity(Guid.NewGuid(), start, end, first.ProcessName,
            Count(sample => sample.Keys), Count(sample => sample.Clicks), Count(sample => sample.Switches),
            (int)Math.Clamp(_interval.Sum(sample => sample.IdleSeconds), 0, (end - start).TotalSeconds),
            Website: first.Website, ScreenGazeMs: gaze)));
        _interval.Clear();
    }

    private int Count(Func<SignalSample, int> select) => (int)Math.Min(100_000, _interval.Sum(sample => (long)select(sample)));
    private static int Milliseconds(long ticks) => (int)(ticks / TimeSpan.TicksPerMillisecond);
}
