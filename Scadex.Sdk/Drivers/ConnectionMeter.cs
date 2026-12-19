using System.Collections.Concurrent;
using System.Diagnostics;
using Scadex.Sdk.Tags;

namespace Scadex.Sdk.Drivers;

/// <summary>
/// Counts for one driver connection, for its <see cref="DriverConnectionState.Details"/>: how fast values arrive and the
/// quality each of its tags last had. Thread-safe and cheap enough to call for every value. A driver calls
/// <see cref="Value"/> for each value it hands to the tag runtime and <see cref="Message"/> for each message it receives
/// (where a message can hold several values), then reports <see cref="Details"/>.
/// </summary>
public sealed class ConnectionMeter
{
    private readonly RateWindow _values = new();
    private readonly RateWindow _messages = new();
    private readonly ConcurrentDictionary<string, ScadexQualityCode> _quality = new(StringComparer.Ordinal);

    /// <summary>A value for a tag, with the quality it carries.</summary>
    public void Value(string tagPublicId, ScadexQualityCode quality)
    {
        _values.Add();
        _quality[tagPublicId] = quality;
    }

    /// <summary>A quality the driver gave its tags itself (bad when the link drops), which isn't a value from the device.</summary>
    public void Quality(string tagPublicId, ScadexQualityCode quality) => _quality[tagPublicId] = quality;

    /// <summary>A message from the device or broker, whether or not a tag took a value from it.</summary>
    public void Message() => _messages.Add();

    /// <summary>Values per second over the last ten seconds.</summary>
    public double ValuesPerSecond => _values.PerSecond();

    /// <summary>Messages per second over the last ten seconds.</summary>
    public double MessagesPerSecond => _messages.PerSecond();

    /// <summary>The bound tags by the quality of their last value; a tag with none yet is waiting. Forgets tags no longer bound.</summary>
    public (long Good, long Uncertain, long Bad, long Waiting) Tally(IReadOnlyCollection<string> boundTagIds)
    {
        long good = 0, uncertain = 0, bad = 0, waiting = 0;
        foreach (var id in boundTagIds)
        {
            if (!_quality.TryGetValue(id, out var code)) { waiting++; continue; }
            switch (code)
            {
                case ScadexQualityCode.Good: good++; break;
                case ScadexQualityCode.Uncertain: uncertain++; break;
                default: bad++; break;
            }
        }
        if (_quality.Count > boundTagIds.Count)
        {
            var bound = boundTagIds as ISet<string> ?? new HashSet<string>(boundTagIds, StringComparer.Ordinal);
            foreach (var id in _quality.Keys)
                if (!bound.Contains(id)) _quality.TryRemove(id, out _);
        }
        return (good, uncertain, bad, waiting);
    }

    /// <summary>
    /// The fields the gateway publishes under the connection: valuesPerSecond, good, uncertain, bad and waiting, plus
    /// messagesPerSecond when <paramref name="withMessages"/> is set. Numbers have history, so these can be trended.
    /// </summary>
    public Dictionary<string, ScadexValue> Details(IReadOnlyCollection<string> boundTagIds, bool withMessages = false)
    {
        var (good, uncertain, bad, waiting) = Tally(boundTagIds);
        var details = new Dictionary<string, ScadexValue>(StringComparer.Ordinal)
        {
            ["valuesPerSecond"] = ScadexValue.From(Math.Round(ValuesPerSecond, 1)),
            ["good"] = ScadexValue.From(good),
            ["uncertain"] = ScadexValue.From(uncertain),
            ["bad"] = ScadexValue.From(bad),
            ["waiting"] = ScadexValue.From(waiting),
        };
        if (withMessages) details["messagesPerSecond"] = ScadexValue.From(Math.Round(MessagesPerSecond, 1));
        return details;
    }

    /// <summary>Counts in one-second slots, the last ten of them kept.</summary>
    private sealed class RateWindow
    {
        private const int Slots = 10;
        private readonly long[] _counts = new long[Slots];
        private readonly long[] _seconds = new long[Slots];
        private readonly object _gate = new();

        private static long NowSecond() => Stopwatch.GetTimestamp() / Stopwatch.Frequency;

        public void Add()
        {
            var second = NowSecond();
            var slot = (int)(second % Slots);
            lock (_gate)
            {
                if (_seconds[slot] != second) { _seconds[slot] = second; _counts[slot] = 0; }
                _counts[slot]++;
            }
        }

        /// <summary>The average over the last ten whole seconds; the second under way isn't over yet.</summary>
        public double PerSecond()
        {
            var now = NowSecond();
            long total = 0;
            lock (_gate)
                for (var i = 0; i < Slots; i++)
                    if (_seconds[i] < now && _seconds[i] >= now - Slots) total += _counts[i];
            return total / (double)Slots;
        }
    }
}
