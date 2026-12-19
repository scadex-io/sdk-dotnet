using Scadex.Sdk.Modules;

namespace Scadex.Sdk.Tests;

/// <summary>Where each kind of project data goes in the repository, and how a name becomes a file name and back.</summary>
public sealed class ProjectLayoutTests
{
    // ---- names as file names ---------------------------------------------------------------------------------------------------------

    [Theory]
    [InlineData("Motor1", "Motor1")]
    [InlineData("Motor 1", "Motor 1")]
    [InlineData("", "")]
    [InlineData("é-日本-🔑", "é-日本-🔑")]
    [InlineData("a/b", "a%2Fb")]
    [InlineData("a\\b", "a%5Cb")]
    [InlineData("a:b", "a%3Ab")]
    [InlineData("a*b", "a%2Ab")]
    [InlineData("a?b", "a%3Fb")]
    [InlineData("a\"b", "a%22b")]
    [InlineData("a<b>c", "a%3Cb%3Ec")]
    [InlineData("a|b", "a%7Cb")]
    [InlineData("50%", "50%25")]
    [InlineData("%41", "%2541")]
    [InlineData("a\tb", "a%09b")]
    [InlineData("a\nb", "a%0Ab")]
    [InlineData("a\u007fb", "a%7Fb")]
    [InlineData(".git", "%2Egit")]
    [InlineData(".hidden.x", "%2Ehidden.x")]
    [InlineData(".", "%2E")]
    [InlineData("a.", "a%2E")]
    [InlineData("a..", "a.%2E")]
    [InlineData("a ", "a%20")]
    [InlineData("a. ", "a.%20")]
    [InlineData("a.b", "a.b")]
    public void A_name_is_one_path_segment_with_what_a_file_system_or_git_would_mind_written_as_percent_codes(string name, string segment)
    {
        Assert.Equal(segment, ProjectLayout.EncodeSegment(name));
    }

    [Theory]
    [InlineData("a%2Fb", "a/b")]
    [InlineData("%2Egit", ".git")]
    [InlineData("%2F", "/")]
    [InlineData("a%2F", "a/")]
    [InlineData("50%25", "50%")]
    [InlineData("%2541", "%41")]
    [InlineData("%41", "A")]
    [InlineData("%e9", "é")]
    [InlineData("100%", "100%")]
    [InlineData("%", "%")]
    [InlineData("%4", "%4")]
    [InlineData("%zz", "%zz")]
    [InlineData("%%25", "%%")]
    [InlineData("plain", "plain")]
    [InlineData("", "")]
    public void A_segment_is_read_back_and_what_is_not_a_code_is_left_as_it_is(string segment, string name)
    {
        Assert.Equal(name, ProjectLayout.DecodeSegment(segment));
    }

    [Fact]
    public void Every_name_comes_back_as_it_went_in()
    {
        var names = new[]
        {
            "", "a", "Motor 1", ".", "..", "...", " ", "  ", "a ", " a", "a.", ".a", "%", "%%", "%25", "%2F", "a/b/c", "a\\b", "CON", "aux.txt",
            "con:", "a:b*c?d\"e<f>g|h", "tab\there", "line\nbreak", "\u0001\u001f\u007f", "é", "日本語", "🔑", "a\ud800b", "x%y%z%", "100% done.",
            "%2e", "%0", "%00",
        };
        foreach (var name in names)
            Assert.Equal(name, ProjectLayout.DecodeSegment(ProjectLayout.EncodeSegment(name)));
    }

    [Fact]
    public void Random_names_come_back_as_they_went_in_and_never_leave_a_segment_that_a_file_system_would_mind()
    {
        const string Alphabet = "ab. /\\:*?\"<>|%\t\n\u007f 019éあ🔑";
        var random = new Random(20261115);
        for (var round = 0; round < 3_000; round++)
        {
            var name = new string(Enumerable.Range(0, random.Next(0, 12)).Select(_ => Alphabet[random.Next(Alphabet.Length)]).ToArray());
            var segment = ProjectLayout.EncodeSegment(name);

            Assert.Equal(name, ProjectLayout.DecodeSegment(segment));
            Assert.DoesNotContain(segment, c => c is '/' or '\\' or ':' or '*' or '?' or '"' or '<' or '>' or '|' || c < 0x20 || c == 0x7f);
            Assert.False(segment.StartsWith('.'), $"'{segment}' starts with a dot");
            Assert.False(segment.EndsWith(' ') || segment.EndsWith('.'), $"'{segment}' ends with a space or a dot");
        }
    }

    // ---- tags and types as files --------------------------------------------------------------------------------------------------------

    [Theory]
    [InlineData("[default]Plant.Line1.Motor1", "tags/default/Plant/Line1/Motor1.json")]
    [InlineData("[Line_B]A", "tags/Line_B/A.json")]
    [InlineData("Plant.X", "tags/default/Plant/X.json")]
    [InlineData("[SYSTEM]time", "tags/system/time.json")]
    [InlineData("[P]A.b/c", "tags/P/A/b%2Fc.json")]
    [InlineData("[P]A.Motor 1", "tags/P/A/Motor 1.json")]
    public void A_tag_is_a_file_in_its_providers_folder_one_folder_per_part_of_its_path(string path, string file)
    {
        Assert.Equal(file, ProjectLayout.TagFile(path));
    }

    [Theory]
    [InlineData("[default]Motors.Pump", "types/default/Motors/Pump.json")]
    [InlineData("[default]Csw.Motor", "types/default/Csw/Motor.json")]
    [InlineData("Motor", "types/default/Motor.json")]
    public void A_type_is_a_file_in_the_types_tree_of_its_provider(string path, string file)
    {
        Assert.Equal(file, ProjectLayout.TypeFile(path));
    }

    [Fact]
    public void A_file_is_read_back_into_the_path_it_was_made_from()
    {
        foreach (var path in new[] { "[default]Plant.Line1.Motor1", "[Line_B]A", "[system]time", "[P]A.b/c", "[P]A.Motor 1", "[P]A.100%.x", "[P]A.é.日本" })
        {
            Assert.Equal(path, ProjectLayout.TagPathOf(ProjectLayout.TagFile(path)));
            Assert.Equal(path, ProjectLayout.TypePathOf(ProjectLayout.TypeFile(path)));
        }
    }

    [Theory]
    [InlineData("tags/default/Plant/Line1/Motor1.json", "[default]Plant.Line1.Motor1")]
    [InlineData("tags/P/A.json", "[P]A")]
    [InlineData("tags/P/A/b%2Fc.json", "[P]A.b/c")]
    public void A_tag_file_names_the_tag(string file, string path)
    {
        Assert.Equal(path, ProjectLayout.TagPathOf(file));
    }

    [Theory]
    [InlineData("tags/default.json")]           // no tag inside the provider
    [InlineData("tags/P/A.txt")]                // not a document
    [InlineData("tags/P/A")]
    [InlineData("tags/bad name/A.json")]        // not a provider's name
    [InlineData("tags/~/A.json")]               // [~] is never stored
    [InlineData("tags/%2F/A.json")]
    [InlineData("types/P/A.json")]              // another tree
    [InlineData("screens/P/A.json")]
    [InlineData("tags")]
    [InlineData("")]
    [InlineData("TAGS/P/A.json")]
    public void A_file_that_is_not_a_tag_file_names_no_tag(string file)
    {
        Assert.Null(ProjectLayout.TagPathOf(file));
    }

    [Theory]
    [InlineData("types/P/A.json", "[P]A")]
    [InlineData("types/default/Csw/Motor.json", "[default]Csw.Motor")]
    public void A_type_file_names_the_type(string file, string path)
    {
        Assert.Equal(path, ProjectLayout.TypePathOf(file));
    }

    [Theory]
    [InlineData("tags/P/A.json")]
    [InlineData("types/default.json")]
    [InlineData("types/P/A.txt")]
    [InlineData("types/bad name/A.json")]
    public void A_file_that_is_not_a_type_file_names_no_type(string file)
    {
        Assert.Null(ProjectLayout.TypePathOf(file));
    }

    // ---- the format -------------------------------------------------------------------------------------------------------------------------

    [Fact]
    public void The_layout_this_version_writes_is_3_and_the_database_folders_are_the_eight_it_names()
    {
        Assert.Equal(3, ProjectLayout.Format);
        Assert.Equal("scadex.json", ProjectLayout.FormatFile);
        Assert.Equal(["tags", "types", "start-screens", "reports", "dashboards", "event-streams", "alarm-pipelines", "modes"], ProjectLayout.DatabaseFolders);
        Assert.DoesNotContain(ProjectLayout.Screens, ProjectLayout.DatabaseFolders);   // the views are files already
    }

    [Theory]
    [InlineData(null, 1)]
    [InlineData("", 1)]
    [InlineData("   ", 1)]
    [InlineData("not json", 1)]
    [InlineData("{", 1)]
    [InlineData("{}", 1)]
    [InlineData("[3]", 1)]
    [InlineData("3", 1)]
    [InlineData("null", 1)]
    [InlineData("{\"format\":3.5}", 1)]
    [InlineData("{\"Format\":3}", 1)]
    [InlineData("{\"format\":2}", 2)]
    [InlineData("{\"format\":3}", 3)]
    [InlineData("{ \"format\" : 3 , \"other\": true }", 3)]
    [InlineData("{\"format\":12}", 12)]
    public void The_layout_a_file_states_is_its_format_number_and_1_for_anything_else(string? text, int format)
    {
        Assert.Equal(format, ProjectLayout.FormatOf(text));
    }

    // ---- id-keyed documents ----------------------------------------------------------------------------------------------------------------

    [Theory]
    [InlineData("alarm-pipelines", "Pump Alarms!", "3f2a9c1b-0000-4000", "alarm-pipelines/pump-alarms-3f2a9c1b.json")]
    [InlineData("reports", "Q4 Report", "abc", "reports/q4-report-abc.json")]
    [InlineData("modes", "  --Night  Shift--  ", "12345678901234", "modes/night-shift-12345678.json")]
    [InlineData("reports", "", "abc12345", "reports/item-abc12345.json")]
    [InlineData("reports", "!!!", "abc12345", "reports/item-abc12345.json")]
    [InlineData("reports", "Größe", "id1", "reports/gr-e-id1.json")]
    [InlineData("reports", "日本語", "id1", "reports/item-id1.json")]
    [InlineData("reports", "ABC def", "a-b-c-d-e-f-g-h-i-j", "reports/abc-def-abcdefgh.json")]
    public void A_document_with_an_id_is_named_for_what_a_person_called_it_and_the_start_of_its_id(string folder, string name, string id, string file)
    {
        Assert.Equal(file, ProjectLayout.IdFile(folder, name, id));
    }

    [Fact]
    public void A_long_name_is_cut_to_48_characters_without_a_dash_at_the_end()
    {
        var file = ProjectLayout.IdFile("reports", new string('a', 60), "id1");
        var dashed = ProjectLayout.IdFile("reports", new string('a', 47) + " " + new string('b', 20), "id1");

        Assert.Equal($"reports/{new string('a', 48)}-id1.json", file);
        Assert.Equal($"reports/{new string('a', 47)}-id1.json", dashed);
    }

    [Fact]
    public void Two_documents_with_one_name_and_two_ids_are_two_files()
    {
        Assert.NotEqual(ProjectLayout.IdFile("reports", "Same", "aaaaaaaa1"), ProjectLayout.IdFile("reports", "Same", "bbbbbbbb2"));
    }

    // ---- what a file is -------------------------------------------------------------------------------------------------------------------

    [Theory]
    [InlineData("screens/a.json", "views")]
    [InlineData("tags/P/a.json", "tags")]
    [InlineData("types/P/a.json", "types")]
    [InlineData("start-screens/a.json", "start-screens")]
    [InlineData("reports/a.json", "reports")]
    [InlineData("dashboards/a.json", "dashboards")]
    [InlineData("event-streams/a.json", "event-streams")]
    [InlineData("alarm-pipelines/a.json", "alarm-pipelines")]
    [InlineData("modes/a.json", "modes")]
    [InlineData("README.md", "other")]
    [InlineData("scadex.json", "other")]
    [InlineData("other/a.json", "other")]
    [InlineData("", "other")]
    public void Each_file_belongs_to_the_area_its_top_folder_names(string path, string area)
    {
        Assert.Equal(area, ProjectLayout.AreaOf(path));
    }

    [Theory]
    [InlineData("tags/P/a.json", true)]
    [InlineData("types/P/a.json", true)]
    [InlineData("start-screens/a.json", true)]
    [InlineData("modes/a.json", true)]
    [InlineData("screens/a.json", false)]       // the views are files already
    [InlineData("tags/P/a.txt", false)]
    [InlineData("tags/P/a.JSON", false)]
    [InlineData("scadex.json", false)]
    [InlineData("other/a.json", false)]
    [InlineData("a.json", false)]
    public void A_document_is_a_json_file_in_one_of_the_folders_written_from_the_database(string path, bool document)
    {
        Assert.Equal(document, ProjectLayout.IsDocument(path));
    }

    [Fact]
    public void A_tag_or_a_type_is_labelled_with_its_path_and_anything_else_with_its_name()
    {
        Assert.Equal("[P]A.B", ProjectLayout.LabelOf("tags/P/A/B.json", null));
        Assert.Equal("[P]A.B", ProjectLayout.LabelOf("types/P/A/B.json", "{\"name\":\"ignored\"}"));
        Assert.Equal("tags/bad name/A.json", ProjectLayout.LabelOf("tags/bad name/A.json", null));
        Assert.Equal("Night shift", ProjectLayout.LabelOf("modes/night-1234.json", "{\"name\":\"Night shift\"}"));
    }

    [Theory]
    [InlineData("{\"name\":\"\"}")]
    [InlineData("{\"name\":\"   \"}")]
    [InlineData("{\"name\":5}")]
    [InlineData("{\"title\":\"x\"}")]
    [InlineData("[\"name\"]")]
    [InlineData("<<<<<<< HEAD")]            // a file in the middle of a merge conflict
    [InlineData("")]
    [InlineData(null)]
    public void A_document_without_a_usable_name_is_labelled_with_its_file_name(string? content)
    {
        Assert.Equal("night-1234", ProjectLayout.LabelOf("modes/night-1234.json", content));
    }

    [Theory]
    [InlineData("screens/a.json", true)]
    [InlineData("tags/P/A/B.json", true)]
    [InlineData("a", true)]
    [InlineData("a b/c d.json", true)]
    [InlineData("a.b/c..d", true)]
    [InlineData("...", true)]
    [InlineData("", false)]
    [InlineData("  ", false)]
    [InlineData("/etc/passwd", false)]
    [InlineData("../x", false)]
    [InlineData("a/../x", false)]
    [InlineData("a/./x", false)]
    [InlineData("a//x", false)]
    [InlineData("a/", false)]
    [InlineData("a\\b", false)]
    [InlineData("a\0b", false)]
    [InlineData(".git/config", false)]
    [InlineData("a/.git/config", false)]
    [InlineData("a/.git", false)]
    [InlineData(".gitignore", true)]
    public void A_path_git_printed_is_safe_to_use_under_the_project_folder_only_when_it_cannot_climb_out(string path, bool safe)
    {
        Assert.Equal(safe, ProjectLayout.IsSafeRelative(path));
    }
}
