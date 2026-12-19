using Scadex.Sdk.Drivers;
using Scadex.Sdk.Tags;

namespace Scadex.Sdk.Tests;

/// <summary>The counts a driver reports for one connection: how fast values come in, and the quality each bound tag last had.</summary>
public sealed class ConnectionMeterTests
{
    private static async Task<bool> UntilAsync(Func<bool> condition, int milliseconds = 8_000)
    {
        var deadline = Environment.TickCount64 + milliseconds;
        while (Environment.TickCount64 < deadline)
        {
            if (condition()) return true;
            await Task.Delay(20);
        }
        return condition();
    }

    // ---- tally ------------------------------------------------------------------------------------------------------------------------

    [Fact]
    public void A_bound_tag_that_has_had_no_value_is_waiting()
    {
        var meter = new ConnectionMeter();

        Assert.Equal((0L, 0L, 0L, 3L), meter.Tally(["a", "b", "c"]));
    }

    [Fact]
    public void Each_bound_tag_is_counted_by_the_quality_of_its_last_value()
    {
        var meter = new ConnectionMeter();
        meter.Value("a", ScadexQualityCode.Good);
        meter.Value("b", ScadexQualityCode.Good);
        meter.Value("c", ScadexQualityCode.Uncertain);
        meter.Value("d", ScadexQualityCode.Bad);

        Assert.Equal((2L, 1L, 1L, 1L), meter.Tally(["a", "b", "c", "d", "e"]));
    }

    [Fact]
    public void A_later_value_replaces_the_quality_of_an_earlier_one()
    {
        var meter = new ConnectionMeter();
        meter.Value("a", ScadexQualityCode.Bad);
        meter.Value("a", ScadexQualityCode.Good);

        Assert.Equal((1L, 0L, 0L, 0L), meter.Tally(["a"]));
    }

    [Fact]
    public void A_quality_the_driver_gave_itself_counts_in_the_tally_but_is_not_a_value()
    {
        var meter = new ConnectionMeter();
        meter.Quality("a", ScadexQualityCode.Bad);   // the link dropped

        Assert.Equal((0L, 0L, 1L, 0L), meter.Tally(["a"]));
        Assert.Equal(0, meter.ValuesPerSecond);
    }

    [Fact]
    public void A_tag_that_is_no_longer_bound_is_not_counted_and_is_forgotten()
    {
        var meter = new ConnectionMeter();
        meter.Value("a", ScadexQualityCode.Good);
        meter.Value("b", ScadexQualityCode.Good);

        Assert.Equal((1L, 0L, 0L, 0L), meter.Tally(["a"]));   // b is unbound: forgotten here
        Assert.Equal((1L, 0L, 0L, 1L), meter.Tally(["a", "b"]));   // bound again, it has had no value since
    }

    [Fact]
    public void The_bound_tags_may_be_given_as_a_set_or_a_list_alike()
    {
        var meter = new ConnectionMeter();
        meter.Value("a", ScadexQualityCode.Good);
        meter.Value("gone", ScadexQualityCode.Good);

        Assert.Equal((1L, 0L, 0L, 0L), meter.Tally(new HashSet<string>(["a"])));
    }

    [Fact]
    public void Tag_ids_are_compared_exactly()
    {
        var meter = new ConnectionMeter();
        meter.Value("Tag-1", ScadexQualityCode.Good);

        Assert.Equal((0L, 0L, 0L, 1L), meter.Tally(["tag-1"]));
    }

    // ---- rates --------------------------------------------------------------------------------------------------------------------------

    [Fact]
    public void Nothing_has_happened_so_both_rates_are_zero()
    {
        var meter = new ConnectionMeter();

        Assert.Equal(0, meter.ValuesPerSecond);
        Assert.Equal(0, meter.MessagesPerSecond);
    }

    [Fact]
    public async Task The_rate_is_the_count_of_the_last_ten_whole_seconds_over_ten()
    {
        var meter = new ConnectionMeter();
        for (var i = 0; i < 50; i++) meter.Value($"t{i % 5}", ScadexQualityCode.Good);

        // the second under way is not over yet; once it is, all fifty are in the last ten seconds
        Assert.True(await UntilAsync(() => meter.ValuesPerSecond == 5.0), $"The rate was {meter.ValuesPerSecond}.");
        Assert.Equal(0, meter.MessagesPerSecond);
    }

    [Fact]
    public async Task Values_and_messages_are_counted_apart()
    {
        var meter = new ConnectionMeter();
        for (var i = 0; i < 20; i++) meter.Value("a", ScadexQualityCode.Good);
        for (var i = 0; i < 40; i++) meter.Message();

        Assert.True(await UntilAsync(() => meter.ValuesPerSecond == 2.0 && meter.MessagesPerSecond == 4.0), $"{meter.ValuesPerSecond} values, {meter.MessagesPerSecond} messages.");
    }

    [Fact]
    public async Task Counting_from_many_threads_loses_nothing()
    {
        var meter = new ConnectionMeter();

        await Task.WhenAll(Enumerable.Range(0, 8).Select(t => Task.Run(() =>
        {
            for (var i = 0; i < 1_000; i++) meter.Value($"t{t}", ScadexQualityCode.Good);
        })));

        Assert.True(await UntilAsync(() => meter.ValuesPerSecond == 800.0), $"The rate was {meter.ValuesPerSecond}.");
        Assert.Equal((8L, 0L, 0L, 0L), meter.Tally(Enumerable.Range(0, 8).Select(t => $"t{t}").ToList()));
    }

    // ---- details --------------------------------------------------------------------------------------------------------------------------

    [Fact]
    public void The_details_are_the_five_fields_the_gateway_publishes_as_tags_under_the_connection()
    {
        var meter = new ConnectionMeter();
        meter.Value("a", ScadexQualityCode.Good);
        meter.Value("b", ScadexQualityCode.Uncertain);
        meter.Value("c", ScadexQualityCode.Bad);

        var details = meter.Details(["a", "b", "c", "d"]);

        Assert.Equal(["bad", "good", "uncertain", "valuesPerSecond", "waiting"], details.Keys.Order(StringComparer.Ordinal));
        Assert.Equal(ScadexValue.From(1L), details["good"]);
        Assert.Equal(ScadexValue.From(1L), details["uncertain"]);
        Assert.Equal(ScadexValue.From(1L), details["bad"]);
        Assert.Equal(ScadexValue.From(1L), details["waiting"]);
        Assert.Equal(ScadexValueKind.Double, details["valuesPerSecond"].Kind);
    }

    [Fact]
    public void The_messages_rate_is_there_only_when_it_is_asked_for_and_the_counts_are_whole_numbers()
    {
        var meter = new ConnectionMeter();

        var without = meter.Details([]);
        var with = meter.Details([], withMessages: true);

        Assert.False(without.ContainsKey("messagesPerSecond"));
        Assert.Equal(ScadexValueKind.Double, with["messagesPerSecond"].Kind);
        Assert.All(new[] { "good", "uncertain", "bad", "waiting" }, key => Assert.Equal(ScadexValueKind.Int64, with[key].Kind));
    }

    [Fact]
    public async Task The_rates_in_the_details_are_rounded_to_a_tenth()
    {
        var meter = new ConnectionMeter();
        for (var i = 0; i < 7; i++) meter.Value("a", ScadexQualityCode.Good);   // 0.7 a second over ten

        Assert.True(await UntilAsync(() => meter.ValuesPerSecond == 0.7), $"The rate was {meter.ValuesPerSecond}.");

        Assert.Equal(ScadexValue.From(0.7), meter.Details(["a"])["valuesPerSecond"]);
    }

    [Fact]
    public void The_details_forget_the_tags_that_are_not_bound_as_the_tally_does()
    {
        var meter = new ConnectionMeter();
        meter.Value("a", ScadexQualityCode.Good);
        meter.Value("old", ScadexQualityCode.Good);

        meter.Details(["a"]);

        Assert.Equal((0L, 0L, 0L, 1L), meter.Tally(["old"]));
    }
}
