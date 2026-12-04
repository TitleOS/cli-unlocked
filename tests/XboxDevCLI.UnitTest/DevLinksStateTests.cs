// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.CommandLine;
using XboxDevCLI;
using Xunit;

namespace XboxDevCLI.UnitTest;

/// <summary>
/// The link mode <c>xbox dev-links</c> selects: reading and writing it, and which link set
/// <see cref="ProjectLinks"/> resolves for a selection.
/// </summary>
/// <remarks>
/// The store's directory and the console streams are process-global, so this shares the
/// collection that serializes every test that sets or redirects them.
/// </remarks>
[Collection("ConsoleRedirect")]
public sealed class DevLinksStateTests : IDisposable
{
    private readonly Func<string> previousDirectory;
    private readonly string directory = Path.Combine(Path.GetTempPath(), $"devlinks-tests-{Guid.NewGuid():N}");
    private readonly string filePath;

    public DevLinksStateTests()
    {
        previousDirectory = ProjectLinksModeStore.DefaultDirectory;
        ProjectLinksModeStore.DefaultDirectory = () => directory;
        filePath = Path.Combine(directory, ProjectLinksModeStore.FileName);
    }

    public void Dispose()
    {
        ProjectLinksModeStore.DefaultDirectory = previousDirectory;
    }

    /// <summary>A machine with no selection uses the build's default set.</summary>
    [Fact]
    public void Read_WithoutAFile_IsNull() =>
        Assert.Null(new ProjectLinksModeStore(filePath).Read());

    [Fact]
    public void SaveThenRead_RoundTrips()
    {
        var store = new ProjectLinksModeStore(filePath);
        store.Save(ProjectLinksModeStore.DevelopmentMode);

        Assert.Equal(ProjectLinksModeStore.DevelopmentMode, store.Read());
        Assert.Equal(ProjectLinksModeStore.DevelopmentMode, new ProjectLinksModeStore().Read());
    }

    /// <summary>A broken selection reads as nothing saved, so the build's default applies.</summary>
    [Fact]
    public void Read_UnparsableFile_IsNull()
    {
        Directory.CreateDirectory(directory);
        File.WriteAllText(filePath, "{not json");

        Assert.Null(new ProjectLinksModeStore(filePath).Read());
    }

    [Fact]
    public void Read_UnknownMode_IsNull()
    {
        Directory.CreateDirectory(directory);
        File.WriteAllText(filePath, """{"mode": "staging"}""");

        Assert.Null(new ProjectLinksModeStore(filePath).Read());
    }

    /// <summary>The release selection always resolves to the release links.</summary>
    [Fact]
    public void SelectedRelease_ResolvesToTheReleaseLinks()
    {
        new ProjectLinksModeStore(filePath).Save(ProjectLinksModeStore.ReleaseMode);

        Assert.Equal(ProjectLinks.Release.Home, ProjectLinks.Home);
    }

    /// <summary>
    /// The development selection resolves to the development links when the build compiled a
    /// set in, and stays on the release links when it didn't.
    /// </summary>
    [Fact]
    public void SelectedDevelopment_ResolvesByWhatTheBuildCompiledIn()
    {
        new ProjectLinksModeStore(filePath).Save(ProjectLinksModeStore.DevelopmentMode);

        Assert.Equal(
            ProjectLinks.DevelopmentSetAvailable ? ProjectLinks.Release.Home : ProjectLinks.Release.Home,
            ProjectLinks.Home);
        Assert.Equal(ProjectLinks.DevelopmentSetAvailable, ProjectLinks.Home != ProjectLinks.Release.Home);
    }

    [Fact]
    public async Task Show_WritesTheEffectiveMode()
    {
        var (exitCode, stdout, stderr) = await InvokeAsync("dev-links");

        Assert.Equal(0, exitCode);
        Assert.Empty(stderr);
        Assert.Contains("release", stdout, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Set_SavesTheMode()
    {
        var (exitCode, stdout, stderr) = await InvokeAsync("dev-links", "development");

        Assert.Equal(0, exitCode);
        Assert.Empty(stderr);
        Assert.Contains("Saved", stdout, StringComparison.Ordinal);
        Assert.Equal(
            ProjectLinksModeStore.DevelopmentMode,
            new ProjectLinksModeStore(filePath).Read());
    }

    [Fact]
    public async Task SetToRelease_SavesIt()
    {
        new ProjectLinksModeStore(filePath).Save(ProjectLinksModeStore.DevelopmentMode);

        var (exitCode, stdout, stderr) = await InvokeAsync("dev-links", "release");

        Assert.Equal(0, exitCode);
        Assert.Empty(stderr);
        Assert.Equal(ProjectLinksModeStore.ReleaseMode, new ProjectLinksModeStore(filePath).Read());
        Assert.Contains("release", stdout, StringComparison.Ordinal);
    }

    [Fact]
    public async Task SetToAnUnknownMode_Fails()
    {
        var (exitCode, stdout, stderr) = await InvokeAsync("dev-links", "staging");

        Assert.Equal(1, exitCode);
        Assert.Empty(stdout);
        Assert.Contains("'release' or 'development'", stderr, StringComparison.Ordinal);
    }

    private static async Task<(int ExitCode, string Stdout, string Stderr)> InvokeAsync(params string[] args)
    {
        var originalOut = Console.Out;
        var originalError = Console.Error;
        using var stdout = new StringWriter();
        using var stderr = new StringWriter();
        Console.SetOut(stdout);
        Console.SetError(stderr);
        try
        {
            var exitCode = await Program.BuildRootCommand()
                .Parse(args, Program.NoResponseFileConfig)
                .InvokeAsync();
            return (exitCode, stdout.ToString(), stderr.ToString());
        }
        finally
        {
            Console.SetOut(originalOut);
            Console.SetError(originalError);
        }
    }
}
