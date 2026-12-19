namespace Scadex.Sdk;

public static class ScadexSdk
{
    /// <summary>
    /// The module contract this SDK defines. A module declares the version it
    /// was built against in the <c>sdkVersion</c> field of its module.json.
    /// </summary>
    public static Version ContractVersion { get; } = typeof(ScadexSdk).Assembly.GetName().Version!;
}
