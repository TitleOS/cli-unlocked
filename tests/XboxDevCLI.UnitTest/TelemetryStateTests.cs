// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.CommandLine;
using XboxDevCLI.Telemetry;
using Xunit;

namespace XboxDevCLI.UnitTest;

/// <summary>
/// The telemetry branch <c>xbox telemetry</c> selects: reading and writing it, and how the
/// selection layers into the configuration every invocation loads.
/// </summary>
/// <remarks>
/// The store's directory and the console streams are process-global, so this shares the collection
/// that serializes every test that sets or redirects them.
/// </remarks>
[Collection("ConsoleRedirect")]
public sealed class TelemetryStateTests : IDisposable
{
    private readonly Func<string> previousDirectory;
    private readonly string directory = Path.Combine(Path.GetTempPath(), $"telemetry-tests-{Guid.NewGuid():N}");
    private readonly string filePath;

    public TelemetryStateTests()
    {
        previousDirectory = TelemetryStateStore.DefaultDirectory;
        TelemetryStateStore.DefaultDirectory = () => directory;
        filePath = Path.Combine(directory, TelemetryStateStore.FileName);
    }

    public void Dispose()
    {
        TelemetryStateStore.DefaultDirectory = previousDirectory;
    }

    /// <summary>A machine with no selection collects no telemetry.</summary>
    [Fact]
    public void Read_WithoutAFile_IsTheDefaultBranch() =>
        Assert.Equal(TelemetryStateStore.DefaultBranch, new TelemetryStateStore(filePath).Read());

    [Fact]
    public void SaveThenRead_RoundTrips()
    {
        var store = new TelemetryStateStore(filePath);
        store.Save("main");

        Assert.Equal("main", store.Read());
        Assert.Equal("main", new TelemetryStateStore().Read());
    }

    /// <summary>A broken selection reads as the default, which turns telemetry off, never on.</summary>
    [Fact]
    public void Read_UnparsableFile_IsTheDefaultBranch()
    {
        Directory.CreateDirectory(directory);
        File.WriteAllText(filePath, "{not json");

        Assert.Equal(TelemetryStateStore.DefaultBranch, new TelemetryStateStore(filePath).Read());
    }

    [Fact]
    public void Read_BlankBranch_IsTheDefaultBranch()
    {
        Directory.CreateDirectory(directory);
        File.WriteAllText(filePath, """{"branch": "  "}""");

        Assert.Equal(TelemetryStateStore.DefaultBranch, new TelemetryStateStore(filePath).Read());
    }

    /// <summary>The default selection, or none, turns telemetry off at the configuration layer.</summary>
    [Fact]
    public void Selection_DisablesTelemetryByDefault()
    {
        var parseResult = Program.BuildRootCommand().Parse("telemetry", Program.NoResponseFileConfig);

        Assert.Equal(bool.FalseString, Program.LoadConfiguration(parseResult)["Telemetry:Enabled"]);
    }

    /// <summary>Any other selected branch leaves the collection behavior of the build.</summary>
    [Fact]
    public void SelectedBranch_LeavesTelemetryOn()
    {
        new TelemetryStateStore(filePath).Save("main");

        var parseResult = Program.BuildRootCommand().Parse("telemetry", Program.NoResponseFileConfig);

        Assert.Equal(bool.TrueString, Program.LoadConfiguration(parseResult)["Telemetry:Enabled"]);
    }

    [Fact]
    public void RemovedSelection_TurnsTelemetryOff()
    {
        new TelemetryStateStore(filePath).Save(TelemetryStateStore.DefaultBranch);

        var parseResult = Program.BuildRootCommand().Parse("telemetry", Program.NoResponseFileConfig);

        Assert.Equal(bool.FalseString, Program.LoadConfiguration(parseResult)["Telemetry:Enabled"]);
    }

    /// <summary>The one-command opt-out wins over a selected branch, as before.</summary>
    [Fact]
    public void DisableTelemetryOption_StillWins()
    {
        new TelemetryStateStore(filePath).Save("main");

        var parseResult = Program.BuildRootCommand()
            .Parse("telemetry --disable-telemetry", Program.NoResponseFileConfig);

        Assert.Equal(bool.FalseString, Program.LoadConfiguration(parseResult)["Telemetry:Enabled"]);
    }

    [Fact]
    public async Task Show_WritesTheSavedSelection()
    {
        new TelemetryStateStore(filePath).Save("main");

        var (exitCode, stdout, stderr) = await InvokeAsync("telemetry");

        Assert.Equal(0, exitCode);
        Assert.Empty(stderr);
        Assert.Contains("main", stdout, StringComparison.Ordinal);
        Assert.Contains("enabled", stdout, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Set_SavesTheBranchForTheNextRun()
    {
        var (exitCode, stdout, stderr) = await InvokeAsync("telemetry", "main");

        Assert.Equal(0, exitCode);
        Assert.Empty(stderr);
        Assert.Contains("Saved", stdout, StringComparison.Ordinal);
        Assert.Contains("main", stdout, StringComparison.Ordinal);
        Assert.Equal("main", new TelemetryStateStore(filePath).Read());
    }

    [Fact]
    public async Task SetToRemoved_TurnsTelemetryBackOff()
    {
        new TelemetryStateStore(filePath).Save("main");

        var (exitCode, stdout, _) = await InvokeAsync("telemetry", "removed");

        Assert.Equal(0, exitCode);
        Assert.Equal(TelemetryStateStore.DefaultBranch, new TelemetryStateStore(filePath).Read());
        Assert.Contains("disabled", stdout, StringComparison.Ordinal);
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
