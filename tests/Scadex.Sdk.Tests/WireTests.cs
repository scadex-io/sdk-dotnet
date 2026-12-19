using Google.Protobuf;
using Google.Protobuf.Reflection;
using Scadex.Sdk.Wire.V1;

namespace Scadex.Sdk.Tests;

/// <summary>
/// The event wire format (scadex_events_v1.proto): what goes between the gateway and anything that reads its values from the event backbone.
/// A reader written against one build must read what another writes, so field numbers, the kinds on the wire and what an old reader does with
/// a field it does not know are what these pin.
/// </summary>
public sealed class WireTests
{
    private static byte[] Bytes(params byte[] bytes) => bytes;

    // ---- the bytes on the wire ---------------------------------------------------------------------------------------------------------

    [Fact]
    public void Each_case_of_a_value_is_written_under_its_field_number_and_wire_type()
    {
        Assert.Equal(Bytes(0x08, 0x01), new CanonicalValue { BoolValue = true }.ToByteArray());
        Assert.Equal(Bytes(0x10, 0x01), new CanonicalValue { Int64Value = -1 }.ToByteArray());                       // sint64: zig-zag, -1 is 1
        Assert.Equal(Bytes(0x10, 0xAC, 0x02), new CanonicalValue { Int64Value = 150 }.ToByteArray());               // 150 is 300 zig-zagged
        Assert.Equal(Bytes(0x18, 0x96, 0x01), new CanonicalValue { Uint64Value = 150 }.ToByteArray());
        Assert.Equal(Bytes(0x21, 0, 0, 0, 0, 0, 0, 0xF0, 0x3F), new CanonicalValue { DoubleValue = 1.0 }.ToByteArray());
        Assert.Equal(Bytes(0x2A, 0x03, (byte)'a', (byte)'b', (byte)'c'), new CanonicalValue { StringValue = "abc" }.ToByteArray());
        Assert.Equal(Bytes(0x32, 0x02, 0x01, 0x02), new CanonicalValue { BytesValue = ByteString.CopyFrom(1, 2) }.ToByteArray());
        Assert.Equal(Bytes(0x3A, 0x02, (byte)'{', (byte)'}'), new CanonicalValue { JsonValue = "{}" }.ToByteArray());
        Assert.Equal(Bytes(0x40, 0x00), new CanonicalValue { NullValue = false }.ToByteArray());
    }

    [Fact]
    public void A_value_that_is_set_is_on_the_wire_even_when_it_is_the_default_because_the_case_is_the_information()
    {
        Assert.Equal(Bytes(0x08, 0x00), new CanonicalValue { BoolValue = false }.ToByteArray());
        Assert.Equal(Bytes(0x10, 0x00), new CanonicalValue { Int64Value = 0 }.ToByteArray());
        Assert.Equal(Bytes(0x2A, 0x00), new CanonicalValue { StringValue = "" }.ToByteArray());
        Assert.Equal(Bytes(0x32, 0x00), new CanonicalValue { BytesValue = ByteString.Empty }.ToByteArray());
    }

    [Fact]
    public void A_value_with_no_case_is_no_bytes_and_reads_back_as_no_case()
    {
        Assert.Empty(new CanonicalValue().ToByteArray());

        var back = CanonicalValue.Parser.ParseFrom(Array.Empty<byte>());

        Assert.Equal(CanonicalValue.ValueOneofCase.None, back.ValueCase);
    }

    [Fact]
    public void A_tag_value_with_nothing_set_is_no_bytes_and_each_field_has_its_number()
    {
        Assert.Empty(new TagValue().ToByteArray());
        Assert.Equal(Bytes(0x08, 0x01), new TagValue { TagId = 1 }.ToByteArray());
        Assert.Equal(Bytes(0x10, 0x02), new TagValue { Sequence = 2 }.ToByteArray());
        Assert.Equal(Bytes(0x18, 0x03), new TagValue { TimelineSequence = 3 }.ToByteArray());
        Assert.Equal(Bytes(0x20, 0x01), new TagValue { TimestampNs = -1 }.ToByteArray());                    // sint64
        Assert.Equal(Bytes(0x28, 0x01), new TagValue { Quality = QualityCode.Good }.ToByteArray());
        Assert.Equal(Bytes(0x32, 0x01, (byte)'x'), new TagValue { QualityDetail = "x" }.ToByteArray());
        Assert.Equal(Bytes(0x3A, 0x02, 0x08, 0x01), new TagValue { Value = new CanonicalValue { BoolValue = true } }.ToByteArray());
        Assert.Equal(Bytes(0x42, 0x01, (byte)'c'), new TagValue { CorrelationId = "c" }.ToByteArray());
        Assert.Equal(Bytes(0x4A, 0x01, (byte)'m'), new TagValue { ProducerModuleId = "m" }.ToByteArray());
        Assert.Equal(Bytes(0x52, 0x02, 0x10, 0x01), new TagValue { RawValue = new CanonicalValue { Int64Value = -1 } }.ToByteArray());
    }

    [Fact]
    public void A_batch_is_its_schema_version_its_id_and_its_values_one_after_another()
    {
        var batch = new TagValueBatch { SchemaVersion = 1, BatchId = "b" };
        batch.Values.Add(new TagValue { TagId = 1 });
        batch.Values.Add(new TagValue { TagId = 2 });

        Assert.Equal(Bytes(0x08, 0x01, 0x12, 0x01, (byte)'b', 0x1A, 0x02, 0x08, 0x01, 0x1A, 0x02, 0x08, 0x02), batch.ToByteArray());
    }

    // ---- the field numbers, from the schema itself ------------------------------------------------------------------------------------------

    public static IEnumerable<object[]> FieldNumbers =>
    [
        ["CanonicalValue", "bool_value", 1], ["CanonicalValue", "int64_value", 2], ["CanonicalValue", "uint64_value", 3], ["CanonicalValue", "double_value", 4],
        ["CanonicalValue", "string_value", 5], ["CanonicalValue", "bytes_value", 6], ["CanonicalValue", "json_value", 7], ["CanonicalValue", "null_value", 8],
        ["TagValue", "tag_id", 1], ["TagValue", "sequence", 2], ["TagValue", "timeline_sequence", 3], ["TagValue", "timestamp_ns", 4], ["TagValue", "quality", 5],
        ["TagValue", "quality_detail", 6], ["TagValue", "value", 7], ["TagValue", "correlation_id", 8], ["TagValue", "producer_module_id", 9], ["TagValue", "raw_value", 10],
        ["TagValueBatch", "schema_version", 1], ["TagValueBatch", "batch_id", 2], ["TagValueBatch", "values", 3],
        ["TagMetadataEvent", "schema_version", 1], ["TagMetadataEvent", "event_id", 2], ["TagMetadataEvent", "timeline_sequence", 3], ["TagMetadataEvent", "timestamp_ns", 4],
        ["TagMetadataEvent", "kind", 5], ["TagMetadataEvent", "tag_id", 6], ["TagMetadataEvent", "public_id", 7], ["TagMetadataEvent", "path", 8], ["TagMetadataEvent", "tag_kind", 9],
        ["TagMetadataEvent", "enabled", 10], ["TagMetadataEvent", "data_type", 11], ["TagMetadataEvent", "unit", 12], ["TagMetadataEvent", "display_name", 13],
        ["TagMetadataEvent", "description", 14], ["TagMetadataEvent", "producer_module_id", 15],
    ];

    [Theory]
    [MemberData(nameof(FieldNumbers))]
    public void A_field_keeps_the_number_it_was_given_because_the_number_is_what_is_on_the_wire(string message, string field, int number)
    {
        var descriptor = ScadexEventsV1Reflection.Descriptor.FindTypeByName<MessageDescriptor>(message);

        Assert.Equal(number, descriptor.FindFieldByName(field).FieldNumber);
    }

    [Fact]
    public void No_message_gives_one_number_to_two_fields()
    {
        foreach (var message in ScadexEventsV1Reflection.Descriptor.MessageTypes)
            Assert.Equal(message.Fields.InDeclarationOrder().Count, message.Fields.InDeclarationOrder().Select(f => f.FieldNumber).Distinct().Count());
    }

    [Fact]
    public void The_enums_keep_their_numbers_and_an_unset_one_is_zero()
    {
        Assert.Equal(0, (int)QualityCode.Unspecified);
        Assert.Equal(1, (int)QualityCode.Good);
        Assert.Equal(2, (int)QualityCode.Uncertain);
        Assert.Equal(3, (int)QualityCode.Bad);
        Assert.Equal(0, (int)MetadataEventKind.Unspecified);
        Assert.Equal(1, (int)MetadataEventKind.TagCreated);
        Assert.Equal(2, (int)MetadataEventKind.TagUpdated);
        Assert.Equal(3, (int)MetadataEventKind.TagDeleted);
        Assert.Equal(QualityCode.Unspecified, new TagValue().Quality);
        Assert.Equal(MetadataEventKind.Unspecified, new TagMetadataEvent().Kind);
    }

    [Fact]
    public void The_messages_are_in_the_package_the_readers_name()
    {
        Assert.Equal("scadex.events.v1", ScadexEventsV1Reflection.Descriptor.Package);
        Assert.Equal("scadex.events.v1.TagValue", TagValue.Descriptor.FullName);
        Assert.Equal("Scadex.Sdk.Wire.V1", typeof(TagValue).Namespace);
    }

    // ---- round trips ------------------------------------------------------------------------------------------------------------------------

    public static IEnumerable<object[]> Values =>
    [
        [new CanonicalValue { BoolValue = true }],
        [new CanonicalValue { BoolValue = false }],
        [new CanonicalValue { Int64Value = long.MinValue }],
        [new CanonicalValue { Int64Value = long.MaxValue }],
        [new CanonicalValue { Int64Value = 0 }],
        [new CanonicalValue { Uint64Value = ulong.MaxValue }],
        [new CanonicalValue { DoubleValue = double.MaxValue }],
        [new CanonicalValue { DoubleValue = -0.0 }],
        [new CanonicalValue { DoubleValue = double.PositiveInfinity }],
        [new CanonicalValue { DoubleValue = double.Epsilon }],
        [new CanonicalValue { StringValue = "" }],
        [new CanonicalValue { StringValue = "é 日本 🔑 \n \0" }],
        [new CanonicalValue { BytesValue = ByteString.Empty }],
        [new CanonicalValue { BytesValue = ByteString.CopyFrom(Enumerable.Range(0, 256).Select(i => (byte)i).ToArray()) }],
        [new CanonicalValue { JsonValue = "{\"a\":[1,2,{\"b\":null}]}" }],
        [new CanonicalValue { NullValue = false }],
        [new CanonicalValue { NullValue = true }],
    ];

    [Theory]
    [MemberData(nameof(Values))]
    public void Every_kind_of_value_comes_back_as_it_went_in(CanonicalValue value)
    {
        var bytes = value.ToByteArray();

        var back = CanonicalValue.Parser.ParseFrom(bytes);

        Assert.Equal(value, back);
        Assert.Equal(value.ValueCase, back.ValueCase);
        Assert.Equal(bytes.Length, value.CalculateSize());
        Assert.Equal(bytes, back.ToByteArray());
    }

    [Fact]
    public void Not_a_number_comes_back_as_not_a_number()
    {
        var back = CanonicalValue.Parser.ParseFrom(new CanonicalValue { DoubleValue = double.NaN }.ToByteArray());

        Assert.True(double.IsNaN(back.DoubleValue));
        Assert.Equal(CanonicalValue.ValueOneofCase.DoubleValue, back.ValueCase);
    }

    private static TagValue FullValue() => new()
    {
        TagId = ulong.MaxValue,
        Sequence = 123_456_789_012,
        TimelineSequence = 42,
        TimestampNs = -1_700_000_000_000_000_000,
        Quality = QualityCode.Uncertain,
        QualityDetail = "sensor is warming up — é",
        Value = new CanonicalValue { DoubleValue = 21.5 },
        CorrelationId = "corr-1",
        ProducerModuleId = "io.example.driver",
        RawValue = new CanonicalValue { Int64Value = 215 },
    };

    [Fact]
    public void A_tag_value_with_every_field_set_comes_back_whole()
    {
        var value = FullValue();

        var back = TagValue.Parser.ParseFrom(value.ToByteArray());

        Assert.Equal(value, back);
        Assert.Equal(ulong.MaxValue, back.TagId);
        Assert.Equal(-1_700_000_000_000_000_000, back.TimestampNs);
        Assert.Equal(QualityCode.Uncertain, back.Quality);
        Assert.Equal(215, back.RawValue.Int64Value);
        Assert.Equal(21.5, back.Value.DoubleValue);
    }

    [Fact]
    public void A_raw_value_is_there_only_when_it_was_set()
    {
        var without = TagValue.Parser.ParseFrom(new TagValue { TagId = 1, Value = new CanonicalValue { DoubleValue = 1 } }.ToByteArray());
        var with = TagValue.Parser.ParseFrom(FullValue().ToByteArray());

        Assert.Null(without.RawValue);
        Assert.NotNull(with.RawValue);
    }

    [Fact]
    public void A_batch_keeps_its_values_in_order()
    {
        var batch = new TagValueBatch { SchemaVersion = 1, BatchId = "batch-7" };
        for (var i = 0; i < 1_000; i++) batch.Values.Add(new TagValue { TagId = (ulong)i, Sequence = (ulong)(i * 2), Value = new CanonicalValue { Int64Value = -i } });

        var back = TagValueBatch.Parser.ParseFrom(batch.ToByteArray());

        Assert.Equal(batch, back);
        Assert.Equal(1_000, back.Values.Count);
        Assert.Equal(Enumerable.Range(0, 1_000).Select(i => (ulong)i), back.Values.Select(v => v.TagId));
        Assert.Equal(1u, back.SchemaVersion);
    }

    [Fact]
    public void A_batch_with_nothing_in_it_is_no_bytes()
    {
        Assert.Empty(new TagValueBatch().ToByteArray());
        Assert.Empty(TagValueBatch.Parser.ParseFrom(Array.Empty<byte>()).Values);
    }

    [Fact]
    public void A_metadata_event_with_every_field_set_comes_back_whole()
    {
        var created = new TagMetadataEvent
        {
            SchemaVersion = 1, EventId = "e-1", TimelineSequence = 9, TimestampNs = 1_700_000_000_000_000_000, Kind = MetadataEventKind.TagUpdated, TagId = 77,
            PublicId = "pub-1", Path = "[default]Plant.Tank1.Level", TagKind = "native", Enabled = true, DataType = -3, Unit = "°C", DisplayName = "Level", Description = "Tank level",
            ProducerModuleId = "io.example.driver",
        };

        var back = TagMetadataEvent.Parser.ParseFrom(created.ToByteArray());

        Assert.Equal(created, back);
        Assert.Equal(-3, back.DataType);
        Assert.Equal("°C", back.Unit);
    }

    // ---- what a reader does with what it does not expect ------------------------------------------------------------------------------------

    [Fact]
    public void A_field_this_version_does_not_know_is_kept_and_written_out_again()
    {
        // a newer writer added field 99 (a varint) after tag_id
        byte[] bytes = [0x08, 0x01, 0x98, 0x06, 0x05];

        var value = TagValue.Parser.ParseFrom(bytes);

        Assert.Equal(1ul, value.TagId);
        Assert.Equal(bytes, value.ToByteArray());
        Assert.Equal(bytes.Length, value.CalculateSize());
    }

    [Fact]
    public void An_unknown_field_of_any_wire_type_is_skipped_without_harm()
    {
        byte[] bytes =
        [
            0x08, 0x07,                                  // tag_id = 7
            0xA0, 0x06, 0x2A,                            // field 100, varint
            0xAD, 0x06, 1, 2, 3, 4,                      // field 101, fixed32
            0xB1, 0x06, 1, 2, 3, 4, 5, 6, 7, 8,          // field 102, fixed64
            0xBA, 0x06, 0x03, (byte)'a', (byte)'b', (byte)'c',   // field 103, length-delimited
            0x10, 0x09,                                  // sequence = 9, after the unknown ones
        ];

        var value = TagValue.Parser.ParseFrom(bytes);

        Assert.Equal(7ul, value.TagId);
        Assert.Equal(9ul, value.Sequence);
    }

    [Fact]
    public void A_number_for_a_quality_this_version_does_not_know_is_read_and_kept_as_the_number()
    {
        var value = TagValue.Parser.ParseFrom([0x28, 0x07]);

        Assert.Equal(7, (int)value.Quality);
        Assert.Equal(Bytes(0x28, 0x07), value.ToByteArray());
    }

    [Fact]
    public void When_a_value_is_written_twice_the_last_one_wins_and_the_case_follows_it()
    {
        // bool_value = true, then string_value = "a": the same oneof, so the string replaces the bool
        var value = CanonicalValue.Parser.ParseFrom([0x08, 0x01, 0x2A, 0x01, (byte)'a']);

        Assert.Equal(CanonicalValue.ValueOneofCase.StringValue, value.ValueCase);
        Assert.Equal("a", value.StringValue);
        Assert.False(value.BoolValue);
    }

    [Fact]
    public void Setting_one_case_clears_the_one_before()
    {
        var value = new CanonicalValue { BoolValue = true };

        value.StringValue = "x";
        Assert.Equal(CanonicalValue.ValueOneofCase.StringValue, value.ValueCase);
        Assert.False(value.BoolValue);

        value.ClearValue();
        Assert.Equal(CanonicalValue.ValueOneofCase.None, value.ValueCase);
        Assert.Empty(value.ToByteArray());
    }

    [Fact]
    public void Bytes_that_are_cut_short_or_wrong_are_an_error_and_not_a_wrong_value()
    {
        var whole = FullValue().ToByteArray();

        Assert.Throws<InvalidProtocolBufferException>(() => TagValue.Parser.ParseFrom(whole[..^1]));
        Assert.Throws<InvalidProtocolBufferException>(() => TagValue.Parser.ParseFrom([0x08]));                                  // a tag with no value
        Assert.Throws<InvalidProtocolBufferException>(() => TagValue.Parser.ParseFrom([0x32, 0x05, (byte)'a']));                  // a string longer than what is left
        Assert.Throws<InvalidProtocolBufferException>(() => TagValue.Parser.ParseFrom([0x32, 0x02, 0xFF, 0xFE]));                 // not UTF-8
        Assert.Throws<InvalidProtocolBufferException>(() => TagValue.Parser.ParseFrom([0x80]));                                   // a varint that does not end
    }

    [Fact]
    public void Messages_with_the_same_content_are_equal_and_a_clone_is_apart()
    {
        var a = FullValue();
        var b = FullValue();

        Assert.Equal(a, b);
        Assert.Equal(a.GetHashCode(), b.GetHashCode());

        var clone = a.Clone();
        clone.Value.DoubleValue = 99;

        Assert.Equal(21.5, a.Value.DoubleValue);
        Assert.NotEqual(a, clone);
    }
}
