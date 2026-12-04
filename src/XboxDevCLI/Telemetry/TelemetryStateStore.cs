// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json;
using XboxDevCLI.Services;

namespace XboxDevCLI.Telemetry;

/// <summary>
/// The telemetry branch <c>xbox telemetry</c> selected, saved as <c>{"branch":"..."}</c> in
/// <c>telemetry.json</c> in the CLI state directory. A branch is any name the caller gives;
/// <see cref="TelemetryStateStore.DefaultBranch"/> is the shipped default and means the CLI
/// collects no telemetry.
/// </summary>
internal sealed record TelemetryState(string Branch);

/// <summary>
/// Reads and writes <c>telemetry.json</c>. A file that is missing, unreadable, or unparsable reads
/// as <see cref="TelemetryStateStore.DefaultBranch"/>: a broken selection turns telemetry off,
/// never on. Writes stage a temporary file and rename it into place, so an interrupted write can't
/// leave truncated JSON behind.
/// </summary>
internal sealed class TelemetryStateStore
{
    internal const string FileName = "telemetry.json";
    internal const string DefaultBranch = "removed";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true,
    };

    private readonly string _filePath;

    public TelemetryStateStore()
        : this(Path.Combine(DefaultDirectory(), FileName))
    {
    }

    /// <summary>Where <see cref="TelemetryStateStore()"/> keeps the selection. Tests point it elsewhere.</summary>
    internal static Func<string> DefaultDirectory { get; set; } = CliState.GetDefaultDirectory;

    internal TelemetryStateStore(string filePath)
    {
        _filePath = filePath;
    }

    /// <summary>The selected branch, or <see cref="TelemetryStateStore.DefaultBranch"/> when nothing usable is saved.</summary>
    public string Read()
    {
        try
        {
            // Copy the bytes and close the file before parsing, the way a save replaces the file:
            // sharing delete lets this open succeed while a save is renaming a new file into place.
            using var stream = new FileStream(
                _filePath,
                FileMode.Open,
                FileAccess.Read,
                FileShare.ReadWrite | FileShare.Delete);
            var state = JsonSerializer.Deserialize<TelemetryState>(stream, JsonOptions);
            return string.IsNullOrWhiteSpace(state?.Branch) ? DefaultBranch : state.Branch;
        }
        catch (Exception exception) when (
            exception is JsonException or IOException or UnauthorizedAccessException or ArgumentException)
        {
            // A missing file and a broken one mean the same thing: the default, no telemetry.
            return DefaultBranch;
        }
    }

    /// <summary>Saves <paramref name="branch"/> as the selected branch.</summary>
    public void Save(string branch)
    {
        var directory = Path.GetDirectoryName(_filePath)
            ?? throw new InvalidOperationException($"Could not determine the directory for '{_filePath}'.");
        Directory.CreateDirectory(directory);
        var temporaryPath = $"{_filePath}.{Guid.NewGuid():N}.tmp";
        try
        {
            using (var stream = new FileStream(temporaryPath, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                JsonSerializer.Serialize(stream, new TelemetryState(branch), JsonOptions);
            }

            File.Move(temporaryPath, _filePath, overwrite: true);
        }
        finally
        {
            // Still there only when the write or the rename failed.
            try
            {
                File.Delete(temporaryPath);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
            }
        }
    }
}
