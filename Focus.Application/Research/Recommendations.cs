namespace Focus.Application.Research;

internal static class Recommendations
{
    internal static (string[] Insights, string Advice) For(MetricComparison[] metrics, bool matched, PersonalPattern[] patterns)
    {
        var notes = new List<string>();
        var productivity = metrics.FirstOrDefault(x => x.Name == "Productivity");
        if (productivity is null)
            return ([], "Finish a session and rate your work to start tracking progress.");

        var goals = metrics.Single(x => x.Name == "Goal completion");
        var distractions = metrics.Single(x => x.Name == "Distracting apps");
        if (matched)
        {
            foreach (var rating in metrics.Where(x => x.Unit == "points" && x.Difference is not (null or 0)))
            {
                var change = rating.Difference > 0 ? "rose" : "fell";
                notes.Add($"Your {rating.Name.ToLowerInvariant()} rating {change} from {rating.Previous} to {rating.Current} out of 5.");
            }
        }
        if (goals.Current == 100)
            notes.Add("You completed all your goals.");
        else if (matched && Math.Abs(goals.Difference ?? 0) >= 10)
            notes.Add($"Goal completion changed from {goals.Previous:0.#}% to {goals.Current:0.#}%.");
        if (matched && Math.Abs(distractions.Difference ?? 0) >= 5)
            notes.Add($"Time in distracting apps changed from {distractions.Previous:0.#}% to {distractions.Current:0.#}%.");
        if (matched && notes.Count < 4 && metrics.Single(x => x.Name == "Window switches") is { Difference: { } delta } switches &&
            Math.Abs(delta) >= 1)
            notes.Add($"Window switches per minute changed from {switches.Previous:0.#} to {switches.Current:0.#}.");
        if (matched && notes.Count == 0 && productivity.Eligible && productivity.Difference == 0)
            notes.Add("Your productivity rating stayed the same.");
        if (productivity.Current > productivity.HistoricalMean)
            notes.Add($"Your rating is above your average of {productivity.HistoricalMean:0.##} across {productivity.HistoricalCount} similar sessions.");

        return (notes.Take(4).ToArray(), Suggest(matched, productivity, distractions, patterns));
    }

    internal static string? ForPeriod(MetricComparison[] metrics)
    {
        var productivity = metrics.Single(m => m.Name == "Productivity");
        var distractions = metrics.Single(m => m.Name == "Distracting apps");
        var goals = metrics.Single(m => m.Name == "Goal completion");
        if (distractions.Difference >= 5)
            return "Your share of distracting activity rose. Try closing one distracting app and compare the next few sessions.";
        if (goals.Difference <= -10)
            return "Fewer goals were completed. Try splitting a large goal into two smaller steps.";
        if (productivity.Difference >= .1 && distractions.Difference <= -5)
            return "You rated productivity higher while time in distracting apps fell. Try keeping the same profile rules.";
        if (productivity.Difference >= .1)
            return "Your ratings rose. Repeat a recent session setup and compare your next ratings.";
        if (productivity.Difference <= -.1)
            return "Your ratings fell. Try a shorter session and note how it feels.";
        return null;
    }

    internal static string[] Additional(MetricComparison[] metrics, bool matched, string advice)
    {
        if (!matched)
            return [];
        var actions = new List<string>();
        var goals = metrics.Single(m => m.Name == "Goal completion");
        var distractions = metrics.Single(m => m.Name == "Distracting apps");
        var switches = metrics.Single(m => m.Name == "Window switches");
        if (goals.Difference <= -10 && !advice.Contains("smaller goal", StringComparison.Ordinal))
            actions.Add("Goal completion fell. Break the next task into smaller steps.");
        if (distractions.Difference >= 5 && !advice.Contains("distracting app", StringComparison.Ordinal))
            actions.Add("Distracting activity increased. Try muting notifications in one distracting app.");
        if (switches.Difference >= 1)
            actions.Add("You switched windows more often. Try grouping related work in one window.");
        return actions.Take(2).ToArray();
    }

    private static string Suggest(bool matched, MetricComparison productivity, MetricComparison distractions, PersonalPattern[] patterns)
    {
        if (matched && productivity.Difference > 0)
            return "Try a similar setup next time and compare your ratings again.";
        if (matched && productivity.Difference < 0)
            return distractions.Difference >= 5
                ? "Try closing one distracting app next time and compare your ratings."
                : "Consider a smaller goal next time and see how the session feels.";
        if (patterns.FirstOrDefault() is { } pattern)
            return $"Try varying {pattern.Factor.ToLowerInvariant()} and compare your own ratings across several sessions.";
        return "Choose one specific goal and rate the session afterwards to build a useful history.";
    }
}
