using System;
using System.ComponentModel;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Focus.Avatar.Protocol;
#nullable enable

namespace Focus.Avatar
{
    internal sealed class SessionController : IDisposable
    {
        private readonly CancellationTokenSource stop = new CancellationTokenSource();
        private readonly Func<Guid, string, CancellationToken, Task<string>> exchange;
        private readonly Func<string, AvatarMessage?> readMessage;
        private Task<string>? pending;
        private string verb = "";
        private string? queuedAction;
        private float nextAttempt;
        private int failures;
        private float celebrationEnds;
        private float snapshotAt;
        private float idleSince;
        private bool continuousIdle;
        private bool supportsLive = true;

        public Guid Session { get; }
        public AvatarMessage Snapshot { get; private set; }
        public string Feedback { get; private set; }
        public bool Busy => queuedAction != null || (pending != null && !AvatarProtocol.IsSnapshot(verb));
        public bool HasDesktop { get; }
        public bool AgentReachable { get; private set; }
        public int ShowRequest { get; private set; }
        public bool Celebrating(float now) => now < celebrationEnds;
        public double ActiveSeconds(float now) => AvatarPresentation.ActiveSeconds(Snapshot, now - snapshotAt);
        public AvatarMood Mood(float now) => AvatarPresentation.Mood(Snapshot, Celebrating(now),
            continuousIdle ? now - idleSince : 0);

        public SessionController(Guid session, bool hasDesktop, Func<Guid, string, CancellationToken, Task<string>> exchange,
            Func<string, AvatarMessage?> readMessage)
        {
            Session = session;
            HasDesktop = hasDesktop;
            this.exchange = exchange;
            this.readMessage = readMessage;
            Snapshot = AvatarMessage.Reply(session, "offline");
            Feedback = session == Guid.Empty ? "Pair with a session to connect." : "Connecting to Agent…";
        }

        public void Tick(float now)
        {
            if (pending is { IsCompleted: true } completed)
                Receive(now, completed);
            if (pending != null || Session == Guid.Empty)
                return;
            if (queuedAction is { } action)
            {
                queuedAction = null;
                if (Allows(action))
                {
                    Send(action);
                    return;
                }
                Feedback = "Session changed. Check the latest status.";
            }
            if (now >= nextAttempt)
                Send(UseLive(Snapshot) ? AvatarProtocol.LiveSnapshot : AvatarProtocol.Snapshot);
        }

        private bool UseLive(AvatarMessage snapshot) => supportsLive && snapshot.status == "Active" &&
            (snapshot.telemetryAllowed || snapshot.cameraState == "Processing");

        public void Command(string action)
        {
            if (!CanCommand(action))
                return;
            Feedback = action is AvatarProtocol.OpenDesktop or AvatarProtocol.FinishSession ? "Opening Focus Assistant…" : "Sending to API…";
            if (pending == null)
                Send(action);
            else
                queuedAction = action;
        }

        public bool CanCommand(string action) => Session != Guid.Empty && !Busy && Allows(action);

        private bool Allows(string action) => action == AvatarProtocol.OpenDesktop
            ? HasDesktop
            : (action != AvatarProtocol.FinishSession || HasDesktop) && AvatarProtocol.CanSend(action, Snapshot.status);

        private void Send(string action)
        {
            verb = action;
            pending = exchange(Session, action, stop.Token);
        }

        private void Receive(float now, Task<string> completed)
        {
            try
            {
                var reply = readMessage(completed.GetAwaiter().GetResult());
                if (reply == null || !reply.IsValid(Session) ||
                    (AvatarProtocol.IsSnapshot(verb) && reply.result == "accepted") ||
                    (!AvatarProtocol.IsSnapshot(verb) && reply.result == "ok"))
                    throw new InvalidDataException();

                AgentReachable = true;
                if (verb == AvatarProtocol.LiveSnapshot && reply.result == "rejected")
                {
                    supportsLive = false;
                    nextAttempt = now;
                    return;
                }
                if (AvatarProtocol.IsSnapshot(verb))
                    ShowRequest = reply.showRequest;
                if (reply.result == "ok")
                {
                    if (AvatarPresentation.ShouldCelebrate(Snapshot.status, reply.status))
                        celebrationEnds = now + (reply.intensity == "Active" ? 4 : 2);
                    var idle = AvatarPresentation.DisplayState(reply) == "Idle";
                    if (idle && !continuousIdle)
                        idleSince = now;
                    continuousIdle = idle;
                    Snapshot = reply;
                    snapshotAt = now;
                    failures = 0;
                    nextAttempt = now + (UseLive(reply) ? .4f : 2f);
                }
                else if (!AvatarProtocol.IsSnapshot(verb))
                {
                    Feedback = verb is AvatarProtocol.OpenDesktop or AvatarProtocol.FinishSession && reply.result == "accepted"
                        ? "Focus Assistant opened." : Message(reply.result);
                    nextAttempt = now;
                }
                else
                {
                    Disconnect(now, Message(reply.result));
                    Snapshot.themeBackground = reply.themeBackground;
                    Snapshot.themeSurface = reply.themeSurface;
                    Snapshot.themeText = reply.themeText;
                    Snapshot.themeAccent = reply.themeAccent;
                }
                if (reply.result == "ok" && (Feedback == "Connecting to Agent…" || Feedback.StartsWith("Connection")))
                    Feedback = "";
            }
            catch (Exception error) when (error is IOException or InvalidDataException or TimeoutException or UnauthorizedAccessException or
                ArgumentException or OperationCanceledException or Win32Exception or NotSupportedException)
            {
                AgentReachable = false;
                Disconnect(now, AvatarProtocol.IsSnapshot(verb)
                    ? "Connection unavailable. Retrying…" : "Connection lost. Check the session before retrying.");
            }
            finally
            {
                pending = null;
            }
        }

        private void Disconnect(float now, string message)
        {
            var oldVisibility = Snapshot.visibility;
            Snapshot = AvatarMessage.Reply(Session, "offline");
            // Until preferences can be refreshed, preserve an explicit request to stay hidden.
            Snapshot.visibility = oldVisibility;
            celebrationEnds = 0;
            continuousIdle = false;
            Feedback = message;
            failures = Math.Min(3, failures + 1);
            nextAttempt = now + (1 << failures);
        }

        private static string Message(string result) => result switch
        {
            "accepted" => "Change accepted by API.",
            "unauthorized" => "Connection requires Agent sign-in.",
            "missing" => "Connection cannot access this session.",
            "limited" => "Connection rate limited. Try again shortly.",
            "offline" => "Connection to API unavailable. Retrying…",
            "conflict" => "Session changed. Check the latest status.",
            _ => "The API rejected this action."
        };

        public void Dispose()
        {
            stop.Cancel();
            if (pending != null)
                _ = pending.ContinueWith(task => { _ = task.Exception; }, TaskContinuationOptions.OnlyOnFaulted);
            stop.Dispose();
        }
    }
}
