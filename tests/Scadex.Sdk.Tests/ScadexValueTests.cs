using System.Text.Json;
using Scadex.Sdk.Tags;

namespace Scadex.Sdk.Tests;

/// <summary>The value a tag holds: one of eight kinds, made by a factory, compared by kind and content, and read from JSON by what the number is.</summary>
public sealed class ScadexValueTests
{
    private static JsonElement Json(string text) => JsonDocument.Parse(text).RootElement.Clone();

    private static (ScadexValueKind, object?) Pair(ScadexValue value) => (value.Kind, value.Value);

    // ---- the factories -------------------------------------------------------------------------------------------------------------

    [Fact]
    public void Null_is_a_kind_of_its_own_with_nothing_in_it()
    {
        var value = ScadexValue.Null();

        Assert.Equal(ScadexValueKind.Null, value.Kind);
        Assert.Null(value.Value);
    }

    [Fact]
    public void Each_factory_makes_its_kind_and_keeps_the_value_as_given()
    {
        Assert.Equal((ScadexValueKind.Boolean, (object)true), Pair(ScadexValue.From(true)));
        Assert.Equal((ScadexValueKind.Boolean, (object)false), Pair(ScadexValue.From(false)));
        Assert.Equal((ScadexValueKind.Int64, (object)(-5L)), Pair(ScadexValue.From(-5L)));
        Assert.Equal((ScadexValueKind.UInt64, (object)ulong.MaxValue), Pair(ScadexValue.From(ulong.MaxValue)));
        Assert.Equal((ScadexValueKind.Double, (object)2.5), Pair(ScadexValue.From(2.5)));
        Assert.Equal((ScadexValueKind.String, (object)"text"), Pair(ScadexValue.From("text")));
        Assert.Equal((ScadexValueKind.String, (object)""), Pair(ScadexValue.From("")));
    }

    [Fact]
    public void The_kind_follows_the_type_of_the_argument_not_its_size()
    {
        Assert.Equal(ScadexValueKind.Int64, ScadexValue.From(1L).Kind);
        Assert.Equal(ScadexValueKind.UInt64, ScadexValue.From(1UL).Kind);
        Assert.Equal(ScadexValueKind.Double, ScadexValue.From(1.0).Kind);
        Assert.Equal(ScadexValueKind.Int64, ScadexValue.From(int.MaxValue).Kind);   // an int widens to a long
        Assert.Equal(ScadexValueKind.Double, ScadexValue.From(1.5f).Kind);
    }

    [Fact]
    public void A_value_made_from_bytes_holds_a_copy_so_changing_the_array_later_does_not_change_it()
    {
        byte[] source = [1, 2, 3];

        var value = ScadexValue.From(source);
        source[0] = 99;

        Assert.Equal(ScadexValueKind.Bytes, value.Kind);
        Assert.Equal(new byte[] { 1, 2, 3 }, Assert.IsType<byte[]>(value.Value));
    }

    [Fact]
    public void Empty_bytes_are_bytes_and_not_null()
    {
        var value = ScadexValue.From(Array.Empty<byte>());

        Assert.Equal(ScadexValueKind.Bytes, value.Kind);
        Assert.Empty(Assert.IsType<byte[]>(value.Value));
    }

    [Theory]
    [InlineData("1")]
    [InlineData("\"text\"")]
    [InlineData("null")]
    [InlineData("[1,2,3]")]
    [InlineData("{\"a\": {\"b\": [true, null]}}")]
    [InlineData(" { \"a\" : 1 } ")]
    public void Json_is_kept_as_the_text_it_came_as_when_it_is_valid(string text)
    {
        var value = ScadexValue.FromJson(text);

        Assert.Equal(ScadexValueKind.Json, value.Kind);
        Assert.Equal(text, value.Value);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("{")]
    [InlineData("{'a':1}")]
    [InlineData("[1,]")]
    [InlineData("undefined")]
    [InlineData("1 2")]
    [InlineData("{} {}")]
    public void Json_that_is_not_valid_is_refused_when_the_value_is_made_not_later(string text)
    {
        Assert.ThrowsAny<JsonException>(() => ScadexValue.FromJson(text));
    }

    // ---- from a JSON element ----------------------------------------------------------------------------------------------------------

    [Theory]
    [InlineData("null", ScadexValueKind.Null)]
    [InlineData("true", ScadexValueKind.Boolean)]
    [InlineData("false", ScadexValueKind.Boolean)]
    [InlineData("\"abc\"", ScadexValueKind.String)]
    [InlineData("\"\"", ScadexValueKind.String)]
    [InlineData("0", ScadexValueKind.Int64)]
    [InlineData("-0", ScadexValueKind.Int64)]
    [InlineData("42", ScadexValueKind.Int64)]
    [InlineData("-42", ScadexValueKind.Int64)]
    [InlineData("9223372036854775807", ScadexValueKind.Int64)]
    [InlineData("-9223372036854775808", ScadexValueKind.Int64)]
    [InlineData("9223372036854775808", ScadexValueKind.UInt64)]
    [InlineData("18446744073709551615", ScadexValueKind.UInt64)]
    [InlineData("18446744073709551616", ScadexValueKind.Double)]
    [InlineData("-9223372036854775809", ScadexValueKind.Double)]
    [InlineData("1.5", ScadexValueKind.Double)]
    [InlineData("1.0", ScadexValueKind.Double)]
    [InlineData("-0.25", ScadexValueKind.Double)]
    [InlineData("1e3", ScadexValueKind.Double)]
    [InlineData("1E-3", ScadexValueKind.Double)]
    [InlineData("[]", ScadexValueKind.Json)]
    [InlineData("[1,2]", ScadexValueKind.Json)]
    [InlineData("{}", ScadexValueKind.Json)]
    [InlineData("{\"a\":1}", ScadexValueKind.Json)]
    public void A_JSON_element_becomes_the_narrowest_kind_that_holds_it(string text, ScadexValueKind kind)
    {
        Assert.Equal(kind, ScadexValue.FromJsonElement(Json(text)).Kind);
    }

    [Fact]
    public void A_JSON_number_keeps_its_value_in_the_kind_it_chose()
    {
        Assert.Equal(42L, ScadexValue.FromJsonElement(Json("42")).Value);
        Assert.Equal(long.MinValue, ScadexValue.FromJsonElement(Json("-9223372036854775808")).Value);
        Assert.Equal(9223372036854775808UL, ScadexValue.FromJsonElement(Json("9223372036854775808")).Value);
        Assert.Equal(ulong.MaxValue, ScadexValue.FromJsonElement(Json("18446744073709551615")).Value);
        Assert.Equal(1.5, ScadexValue.FromJsonElement(Json("1.5")).Value);
        Assert.Equal(1000.0, ScadexValue.FromJsonElement(Json("1e3")).Value);
        Assert.Equal(18446744073709551616.0, ScadexValue.FromJsonElement(Json("18446744073709551616")).Value);
    }

    [Fact]
    public void A_number_with_a_fraction_part_is_a_double_even_when_it_is_whole()
    {
        var value = ScadexValue.FromJsonElement(Json("1.0"));

        Assert.Equal(ScadexValueKind.Double, value.Kind);
        Assert.Equal(1.0, value.Value);
        Assert.NotEqual(ScadexValue.From(1L), value);
    }

    [Fact]
    public void An_undefined_element_is_null()
    {
        Assert.Equal(ScadexValue.Null(), ScadexValue.FromJsonElement(default));
    }

    [Fact]
    public void A_string_element_keeps_its_text_with_escapes_resolved()
    {
        Assert.Equal("line\nbreak \"quoted\" é 🔑", ScadexValue.FromJsonElement(Json("\"line\\nbreak \\\"quoted\\\" \\u00e9 \\ud83d\\udd11\"")).Value);
    }

    [Fact]
    public void An_object_or_an_array_element_keeps_its_raw_text_as_written()
    {
        Assert.Equal("{\"a\": [1,  2]}", ScadexValue.FromJsonElement(Json("{\"a\": [1,  2]}")).Value);
        Assert.Equal("[ ]", ScadexValue.FromJsonElement(Json("[ ]")).Value);
    }

    [Fact]
    public void A_JSON_element_that_is_a_valid_object_becomes_a_value_FromJson_would_have_made()
    {
        const string text = "{\"a\":{\"b\":[1,2,3]}}";

        Assert.Equal(ScadexValue.FromJson(text), ScadexValue.FromJsonElement(Json(text)));
    }

    // ---- equality ----------------------------------------------------------------------------------------------------------------------

    private static readonly (ScadexValue, ScadexValue)[] EqualPairs =
    [
        (ScadexValue.Null(), ScadexValue.Null()),
        (ScadexValue.From(true), ScadexValue.From(true)),
        (ScadexValue.From(false), ScadexValue.From(false)),
        (ScadexValue.From(7L), ScadexValue.From(7L)),
        (ScadexValue.From(ulong.MaxValue), ScadexValue.From(ulong.MaxValue)),
        (ScadexValue.From(0.1), ScadexValue.From(0.1)),
        (ScadexValue.From(double.NaN), ScadexValue.From(double.NaN)),
        (ScadexValue.From("a"), ScadexValue.From("a")),
        (ScadexValue.From(""), ScadexValue.From("")),
        (ScadexValue.FromJson("[1]"), ScadexValue.FromJson("[1]")),
    ];

    [Fact]
    public void Values_of_one_kind_with_one_content_are_equal_and_hash_alike()
    {
        foreach (var (a, b) in EqualPairs)
        {
            Assert.Equal(a, b);
            Assert.True(a == b);
            Assert.Equal(a.GetHashCode(), b.GetHashCode());
        }
    }

    private static readonly (ScadexValue, ScadexValue)[] UnequalPairs =
    [
        (ScadexValue.Null(), ScadexValue.From("")),
        (ScadexValue.Null(), ScadexValue.From(0L)),
        (ScadexValue.Null(), ScadexValue.FromJson("null")),
        (ScadexValue.From(true), ScadexValue.From(false)),
        (ScadexValue.From(true), ScadexValue.From(1L)),
        (ScadexValue.From(1L), ScadexValue.From(2L)),
        (ScadexValue.From(1L), ScadexValue.From(1UL)),
        (ScadexValue.From(1L), ScadexValue.From(1.0)),
        (ScadexValue.From(1UL), ScadexValue.From(1.0)),
        (ScadexValue.From(0.1), ScadexValue.From(0.2)),
        (ScadexValue.From("a"), ScadexValue.From("A")),
        (ScadexValue.From("1"), ScadexValue.From(1L)),
        (ScadexValue.From("[1]"), ScadexValue.FromJson("[1]")),
        (ScadexValue.FromJson("[1]"), ScadexValue.FromJson("[ 1 ]")),
    ];

    [Fact]
    public void Values_that_differ_in_kind_or_in_content_are_not_equal()
    {
        foreach (var (a, b) in UnequalPairs)
        {
            Assert.NotEqual(a, b);
            Assert.True(a != b);
        }
    }

    [Fact]
    public void A_value_is_not_equal_to_nothing_or_to_something_else()
    {
        Assert.False(ScadexValue.From(1L).Equals(null));
        Assert.False(ScadexValue.From(1L).Equals((object)1L));
    }

    [Fact]
    public void Values_work_as_dictionary_keys()
    {
        var map = new Dictionary<ScadexValue, string>
        {
            [ScadexValue.From("on")] = "string",
            [ScadexValue.From(1L)] = "long",
            [ScadexValue.From(true)] = "bool",
        };

        Assert.Equal("long", map[ScadexValue.From(1L)]);
        Assert.Equal("string", map[ScadexValue.From("on")]);
        Assert.False(map.ContainsKey(ScadexValue.From(1.0)));
    }

    // ---- into JSON and back --------------------------------------------------------------------------------------------------------------

    private static ScadexValue Through(ScadexValue value) =>
        ScadexValue.FromJsonElement(JsonSerializer.SerializeToElement(value.Value));

    [Fact]
    public void A_value_that_goes_into_JSON_as_its_content_comes_back_as_the_same_value()
    {
        foreach (var value in new[]
        {
            ScadexValue.Null(), ScadexValue.From(true), ScadexValue.From(false),
            ScadexValue.From(0L), ScadexValue.From(-123456789L), ScadexValue.From(long.MaxValue), ScadexValue.From(long.MinValue),
            ScadexValue.From(2.5), ScadexValue.From(-0.001), ScadexValue.From(1e300), ScadexValue.From(double.Epsilon),
            ScadexValue.From(""), ScadexValue.From("text with \"quotes\" and \n lines and é 🔑"),
        })
            Assert.Equal(value, Through(value));
    }

    [Fact]
    public void An_unsigned_value_above_the_signed_range_comes_back_unsigned_but_below_it_comes_back_signed()
    {
        Assert.Equal(ScadexValue.From(ulong.MaxValue), Through(ScadexValue.From(ulong.MaxValue)));
        Assert.Equal(ScadexValue.From((ulong)long.MaxValue + 1), Through(ScadexValue.From((ulong)long.MaxValue + 1)));
        Assert.Equal(ScadexValue.From(5L), Through(ScadexValue.From(5UL)));   // JSON has one kind of integer: the narrowest wins
    }

    [Fact]
    public void A_double_with_no_fraction_comes_back_from_JSON_as_an_integer_because_JSON_does_not_tell_them_apart()
    {
        Assert.Equal(ScadexValue.From(5L), Through(ScadexValue.From(5.0)));
    }

    [Fact]
    public void Json_text_goes_in_as_the_document_and_comes_back_as_the_same_text()
    {
        var value = ScadexValue.FromJson("{\"a\":[1,2,{\"b\":null}]}");

        var back = ScadexValue.FromJsonElement(JsonDocument.Parse((string)value.Value!).RootElement);

        Assert.Equal(value, back);
    }
}
