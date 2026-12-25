using Scadex.Sdk.Drivers;
using Scadex.Sdk.Modules;
using Scadex.Sdk.Tags;

namespace Scadex.Sdk.Tests;

/// <summary>
/// A module is built against one version of the contract and loaded by a gateway of a newer minor: it calls the constructors it was compiled
/// with. A record that gains a constructor parameter loses the old constructor, and an already built module then fails to load. These keep the
/// constructors of the contract's records as they are; a new field belongs in an init-only property (see <c>TagValueUpdate.RawValue</c>) or in a
/// second constructor beside the old one.
/// </summary>
public sealed class ContractShapeTests
{
    private static readonly (Type Type, string[] Parameters)[] Shapes =
    [
        (typeof(ScadexQuality), ["Code", "Detail"]),
        (typeof(TagMetadata), ["Id", "PublicId", "Path", "Kind", "Enabled", "DataType", "Unit", "DisplayName", "Description", "ProducerModuleId", "ProducerInstanceId"]),
        (typeof(TagValueUpdate), ["TagId", "Sequence", "TimelineSequence", "Value", "Quality", "Timestamp", "CorrelationId", "ProducerModuleId"]),
        (typeof(TagCurrentState), ["Tag", "Update"]),
        (typeof(TagWriteCommand), ["TagPublicId", "Value", "PrincipalId", "CorrelationId", "RequestedAt"]),
        (typeof(TagWriteResult), ["Accepted", "Update", "Error"]),
        (typeof(ModuleManifest), ["Id", "Name", "Kind", "Description", "Capabilities", "Technology", "Driver", "RequiresLicense"]),
        (typeof(ModuleStateEntry), ["Key", "Json", "CreatedAt", "UpdatedAt"]),
        (typeof(ModuleOwnedTag), ["Tag", "InstanceId", "Binding"]),
        (typeof(DeviceNode), ["Id", "Name", "HasChildren", "DataType", "Metadata"]),
        (typeof(DriverValueChange), ["SourceId", "Value", "Quality", "SourceTimestamp"]),
        (typeof(DriverConfigurationOption), ["Value", "Label"]),
        (typeof(DriverConfigurationField), ["Key", "Label", "Type", "Required", "Placeholder", "DefaultValue", "Help", "Options"]),
        (typeof(DriverExperienceDescriptor), ["ConnectionLabel", "ConnectionLabelPlural", "ConnectionFields", "RootBrowseId"]),
        (typeof(DriverConnection), ["Id", "Name", "Enabled", "Configuration", "CreatedAt", "UpdatedAt"]),
        (typeof(CreateDriverConnection), ["Name", "Enabled", "Configuration"]),
        (typeof(UpdateDriverConnection), ["Name", "Enabled", "Configuration"]),
        (typeof(DriverConnectionTestResult), ["Success", "Status", "Message", "LatencyMs"]),
        (typeof(DriverBrowseRequest), ["ParentId", "Options"]),
        (typeof(DriverBrowseItem), ["Id", "Label", "Kind", "HasChildren", "DataType", "Binding", "Metadata"]),
        (typeof(DriverBrowseResult), ["Status", "Items", "Message", "ContinuationToken"]),
        (typeof(DriverDiscoverRequest), ["SourceIds", "TargetPath", "Options"]),
        (typeof(DriverTagProposal), ["SourceId", "SuggestedPath", "Kind", "DataType", "Binding", "Metadata"]),
        (typeof(DriverLinkedTag), ["TagId", "Path", "Name", "Enabled", "Binding"]),
        (typeof(DriverConnectionState), ["Id", "Name", "Address", "Enabled", "Connected", "TagCount", "Error", "Details"]),
        (typeof(ModuleValue), ["Path", "Update"]),
        (typeof(ModuleValueBatch), ["Values", "Position", "StreamHead", "MissedMessages"]),
        (typeof(ModuleHistoryQuery), ["TagId", "Path", "Start", "End", "MaxPoints"]),
        (typeof(ModuleHistoryPoint), ["Timestamp", "Value", "Quality"]),
        (typeof(ModuleHistoryGap), ["From", "To"]),
        (typeof(ModuleHistoryResult), ["Points", "PreBoundary", "Samples", "RetainedFrom", "CoveredUntil", "CatchingUp", "Gaps"]),
        (typeof(ModuleTagChange), ["Path", "Current", "Previous", "Initial"]),
        (typeof(ModuleAlarmEvent), ["Event", "AlarmId", "Name", "TagPath", "Severity", "Value", "Quality", "AcknowledgedBy", "At"]),
        (typeof(ModuleMessage), ["Name", "Payload", "Sender"]),
        (typeof(ModuleScriptRequest), ["Source", "PrincipalId", "EventName", "Parameters", "DryRun", "CorrelationId"]),
        (typeof(ModuleScriptWrite), ["Path", "Value", "Applied", "Error"]),
        (typeof(ModuleScriptLog), ["Level", "Message"]),
        (typeof(ModuleScriptResult), ["Ok", "Error", "Value", "Writes", "Logs", "Duration"]),
        (typeof(ProjectApplyError), ["Path", "Message"]),
        (typeof(ProjectApplyResult), ["Created", "Updated", "Deleted", "Errors"]),
        // contract 1.11: what a module puts in the dashboard and keeps in the gateway
        (typeof(ModuleUiManifest), ["Entry", "Styles", "Sections"]),
        (typeof(ModuleNavSection), ["Id", "Title", "Detail", "Icon", "Placement", "Into", "Role", "Landing", "Items"]),
        (typeof(ModuleNavItem), ["Label", "Path", "Icon", "Role", "Heading", "StartClosed", "Children"]),
        (typeof(ModuleNavBadge), ["Count", "Tone", "Label"]),
        (typeof(ModuleDocument), ["Collection", "Id", "Value", "Version", "CreatedAt", "UpdatedAt", "UpdatedBy"]),
        (typeof(ModuleDocumentFilter), ["Field", "Op", "Value"]),
        (typeof(ModuleDocumentQuery), ["Where", "OrderBy", "Descending", "Limit", "Skip"]),
        (typeof(ModuleDocumentPage), ["Items", "Total", "Skip", "Limit"]),
        (typeof(ModuleCollectionInfo), ["Name", "Documents", "Bytes", "UpdatedAt"]),
        (typeof(ModuleAssetInfo), ["Path", "ContentType", "Size", "Sha256", "CreatedAt", "UpdatedAt", "Metadata", "UpdatedBy"]),
        (typeof(ModuleAccess), ["Read", "Write"]),
        // contract 1.13: named queries for modules
        (typeof(ModuleQueryRequest), ["Name", "Parameters", "PrincipalId", "DryRun"]),
        (typeof(ModuleQueryResult), ["Outcome", "Rows", "RowsAffected", "Error"]),
        // contract 1.13: what a dry run answers for a call it doesn't send
        (typeof(ModuleTrialAnswer), ["Call", "Status", "Body"]),
    ];

    private static IEnumerable<string[]> Constructors(Type type) =>
        type.GetConstructors().Select(c => c.GetParameters().Select(p => p.Name!).ToArray());

    [Fact]
    public void Each_record_of_the_contract_still_has_the_constructor_a_module_was_built_with()
    {
        var lost = Shapes
            .Where(shape => !Constructors(shape.Type).Any(parameters => parameters.SequenceEqual(shape.Parameters)))
            .Select(shape => $"{shape.Type.Name}({string.Join(", ", shape.Parameters)})")
            .ToList();

        Assert.True(lost.Count == 0, "A module built against an earlier version will not load, for " + string.Join("; ", lost)
            + ". Keep the old constructor beside a new one, or make the new field an init-only property.");
    }

    [Fact]
    public void A_field_added_after_the_first_version_is_an_init_only_property_and_not_a_constructor_parameter()
    {
        Assert.DoesNotContain("RawValue", Shapes.Single(s => s.Type == typeof(TagValueUpdate)).Parameters);
        Assert.NotNull(typeof(TagValueUpdate).GetProperty("RawValue"));
        Assert.DoesNotContain("BindingFields", Shapes.Single(s => s.Type == typeof(DriverExperienceDescriptor)).Parameters);
        Assert.NotNull(typeof(DriverExperienceDescriptor).GetProperty("BindingFields"));
        Assert.NotNull(typeof(DriverExperienceDescriptor).GetProperty("DiscoverFields"));
        Assert.NotNull(typeof(ModuleScriptRequest).GetProperty("EventValue"));

        foreach (var (type, name) in new[] { (typeof(TagValueUpdate), "RawValue"), (typeof(DriverExperienceDescriptor), "BindingFields"), (typeof(DriverExperienceDescriptor), "DiscoverFields"), (typeof(ModuleScriptRequest), "EventValue") })
        {
            var setter = type.GetProperty(name)!.SetMethod!;
            Assert.Contains(setter.ReturnParameter.GetRequiredCustomModifiers(), m => m.Name == "IsExternalInit");
        }
    }

    [Fact]
    public void Every_record_of_the_contract_listed_here_is_public_and_sealed_so_a_module_cannot_be_broken_by_a_subclass_of_one_it_did_not_know()
    {
        Assert.All(Shapes, shape =>
        {
            Assert.True(shape.Type.IsPublic, shape.Type.Name);
            Assert.True(shape.Type.IsSealed, shape.Type.Name);
        });
    }

    [Fact]
    public void The_optional_parameters_of_the_constructors_a_module_calls_keep_their_defaults()
    {
        var update = new TagValueUpdate(1, 2, 3, ScadexValue.Null(), ScadexQuality.Good, DateTimeOffset.UnixEpoch);
        var field = new DriverConfigurationField("k", "L", DriverConfigurationFieldType.Text);
        var manifest = new ModuleManifest("id", "n", ScadexModuleKind.Driver, "d");
        var request = new ModuleScriptRequest("return 1", "me");
        var batch = new ModuleValueBatch([], 1, 2);
        var result = new ModuleHistoryResult([], null, 0, null);

        Assert.Null(update.CorrelationId);
        Assert.Null(update.ProducerModuleId);
        Assert.Null(update.RawValue);
        Assert.False(field.Required);
        Assert.Null(field.Placeholder);
        Assert.Null(field.DefaultValue);
        Assert.Null(field.Help);
        Assert.Null(field.Options);
        Assert.Null(manifest.Capabilities);
        Assert.Null(manifest.Technology);
        Assert.Null(manifest.Driver);
        Assert.False(manifest.RequiresLicense);
        Assert.Null(request.EventName);
        Assert.Null(request.Parameters);
        Assert.False(request.DryRun);
        Assert.Null(request.CorrelationId);
        Assert.Null(request.EventValue);
        Assert.Null(request.TrialAnswers);
        Assert.Equal(0ul, batch.MissedMessages);
        Assert.Null(result.CoveredUntil);
        Assert.False(result.CatchingUp);
        Assert.Null(result.Gaps);
    }
}
