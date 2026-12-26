namespace Focus.Application.Research;

internal static class PersonalPatterns
{
    internal static PersonalPattern[] Find(SessionMeasures[] history, TimeZoneInfo zone, int minimum,
        Func<SessionMeasures, string, double?> value)
    {
        if (history.Length < minimum)
            return [];
        var results = new List<PersonalPattern>();
        string[] factors = ["Active duration", "Morning", "Distracting apps", "Window switches", "Clicks", "Key presses",
            "Idle", "Paused duration", "Face presence", "Head facing screen", "Goal completion"];
        foreach (var factor in factors)
            foreach (var outcome in new[] { "Productivity", "Concentration" })
            {
                var pairs = history.Select(row => (
                    X: factor == "Morning" ? TimeZoneInfo.ConvertTime(row.Session.StartedAt, zone).Hour is >= 6 and < 12 ? 1d : 0d
                        : value(row, factor),
                    Y: value(row, outcome)))
                    .Where(pair => pair.X.HasValue && pair.Y.HasValue)
                    .Select(pair => (pair.X!.Value, pair.Y!.Value)).ToArray();
                if (pairs.Length < minimum || Correlation(pairs) is not { } rho || Math.Abs(rho) < .45)
                    continue;
                // Require agreement in both chronological halves before surfacing a possible association.
                var middle = pairs.Length / 2;
                if (Correlation(pairs[..middle]) is not { } first || Correlation(pairs[middle..]) is not { } second ||
                    first * rho < .1 || second * rho < .1)
                    continue;
                results.Add(new PersonalPattern(factor, outcome, pairs.Length, rho,
                    rho > 0 ? "Higher values tended to accompany higher ratings." : "Higher values tended to accompany lower ratings."));
            }
        return results.OrderByDescending(x => Math.Abs(x.Spearman)).Take(3).ToArray();
    }

    private static double? Correlation((double X, double Y)[] pairs)
    {
        var x = Ranks(pairs.Select(p => p.X).ToArray());
        var y = Ranks(pairs.Select(p => p.Y).ToArray());
        var scale = Math.Sqrt(x.Sum(v => v * v) * y.Sum(v => v * v));
        return scale == 0 ? null : x.Zip(y, (a, b) => a * b).Sum() / scale;
    }

    private static double[] Ranks(double[] values)
    {
        var ranks = new double[values.Length];
        var order = Enumerable.Range(0, values.Length).OrderBy(i => values[i]).ToArray();
        for (var start = 0; start < order.Length;)
        {
            var end = start + 1;
            while (end < order.Length && values[order[end]] == values[order[start]])
                end++;
            for (var i = start; i < end; i++)
                ranks[order[i]] = (start + end - values.Length) / 2d;
            start = end;
        }
        return ranks;
    }
}
