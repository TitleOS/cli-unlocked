// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

namespace XboxDevCLI;

/// <summary>
/// The web addresses the CLI prints or opens.
/// </summary>
/// <remarks>
/// Which set is active is chosen at run time from the selection <c>xbox dev-links</c> persists:
/// <see cref="Release"/> by default, or the <c>Development</c> set in builds that supply a
/// <c>Development</c> class and define <c>XBOX_DEVELOPMENT_LINKS</c>; see <c>XboxDevCLI.csproj</c>.
/// A build without a <c>Development</c> class always uses <see cref="Release"/>, whatever is
/// selected.
/// </remarks>
internal static partial class ProjectLinks
{
    private static readonly LinkSet ReleaseSet = new(
        Release.Home,
        Release.Documentation,
        Release.TelemetryPolicy,
        Release.NewIssue,
        Release.Releases,
        Release.InstallationGuide,
        Release.ReleaseTags,
        Release.LatestReleaseApi);

#if XBOX_DEVELOPMENT_LINKS
    private static readonly LinkSet DevelopmentSet = new(
        Development.Home,
        Development.Documentation,
        Development.TelemetryPolicy,
        Development.NewIssue,
        Development.Releases,
        Development.InstallationGuide,
        Development.ReleaseTags,
        Development.LatestReleaseApi);
#endif

    internal static string Home => Active.Home;
    internal static string Documentation => Active.Documentation;
    internal static string TelemetryPolicy => Active.TelemetryPolicy;
    internal static string NewIssue => Active.NewIssue;
    internal static string Releases => Active.Releases;
    internal static string InstallationGuide => Active.InstallationGuide;
    internal static string ReleaseTags => Active.ReleaseTags;
    internal static string LatestReleaseApi => Active.LatestReleaseApi;

    /// <summary>Whether this build compiled in a <c>Development</c> set that a selection can switch to.</summary>
    internal static bool DevelopmentSetAvailable =>
#if XBOX_DEVELOPMENT_LINKS
        true;
#else
        false;
#endif

    private static LinkSet Active
    {
        get
        {
#if XBOX_DEVELOPMENT_LINKS
            // The build's default is the Development set; a persisted selection can switch back.
            return new ProjectLinksModeStore().Read() == ProjectLinksModeStore.ReleaseMode
                ? ReleaseSet
                : DevelopmentSet;
#else
            // No Development set is compiled in, so whatever is selected, Release is all there is.
            return ReleaseSet;
#endif
        }
    }

    /// <summary>The links in released builds. Most are go.xbox links, so their targets can change without
    /// a new release.</summary>
    internal static class Release
    {
        internal const string Home = "https://go.xbox/cli";
        internal const string Documentation = "https://go.xbox/cli/docs";
        internal const string TelemetryPolicy = "https://go.xbox/cli/telemetry";

        /// <summary>
        /// A new issue. <c>xbox feedback</c> adds the issue form's query parameters, which the
        /// go.xbox link passes through.
        /// </summary>
        internal const string NewIssue = "https://go.xbox/cli/feedback";

        internal const string Releases = "https://go.xbox/cli/releases";
        internal const string InstallationGuide = "https://go.xbox/cli/install";

        /// <summary>
        /// The page of a release, followed by <c>/</c> and its tag. A redirect wouldn't carry the
        /// tag, so this links to GitHub directly.
        /// </summary>
        internal const string ReleaseTags = "https://github.com/xbox/cli/releases/tag";

        /// <summary>
        /// The latest release's metadata, read by <c>xbox upgrade</c>.
        /// </summary>
        internal const string LatestReleaseApi =
            "https://api.github.com/repos/xbox/cli/releases/latest";
    }

    /// <summary>One set of links, so the active set is picked in one place.</summary>
    private sealed record LinkSet(
        string Home,
        string Documentation,
        string TelemetryPolicy,
        string NewIssue,
        string Releases,
        string InstallationGuide,
        string ReleaseTags,
        string LatestReleaseApi);
}
