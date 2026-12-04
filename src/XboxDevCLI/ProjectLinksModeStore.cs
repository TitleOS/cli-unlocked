// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json;
using XboxDevCLI.Services;

namespace XboxDevCLI;

/// <summary>
/// The link mode <c>xbox dev-links</c> selected, saved as <c>{"mode":"..."}</c> in
/// <c>links.json</c> in the CLI state directory.
/// </summary>
internal sealed record ProjectLinksMode(string? Mode);

/// <summary>
/// Reads and writes <c>links.json</c>. A file that is missing, unreadable, unparsable, or that
/// names an unknown mode reads as <c>null</c>: the build's default set. Writes stage a temporary
/// file and rename it into place, so an interrupted write can't leave truncated JSON behind.
/// </summary>
internal sealed class ProjectLinksModeStore
{
    internal const string FileName = "links.json";
    internal const string ReleaseMode = "release";
    internal const string DevelopmentMode = "development";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true,
    };

    private readonly string _filePath;

    public ProjectLinksModeStore()
        : this(Path.Combine(DefaultDirectory(), FileName))
    {
    }

    /// <summary>Where <see cref="ProjectLinksModeStore()"/> keeps the selection. Tests point it elsewhere.</summary>
    internal static Func<string> DefaultDirectory { get; set; } = CliState.GetDefaultDirectory;

    internal ProjectLinksModeStore(string filePath)
    {
        _filePath = filePath;
    }

    /// <summary>
    /// The selected mode, or <c>null</c> when nothing usable is saved and the build's default
    /// applies.
    /// </summary>
    public string? Read()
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
            var state = JsonSerializer.Deserialize<ProjectLinksMode>(stream, JsonOptions);
            var mode = state?.Mode?.Trim();
            return mode is ReleaseMode or DevelopmentMode ? mode : null;
        }
        catch (Exception exception) when (
            exception is JsonException or IOException or UnauthorizedAccessException or ArgumentException)
        {
            // A missing file and a broken one mean the same thing: the build's default set.
            return null;
        }
    }

    /// <summary>Saves <paramref name="mode"/> as the selected link mode.</summary>
    public void Save(string mode)
    {
        var directory = Path.GetDirectoryName(_filePath)
            ?? throw new InvalidOperationException($"Could not determine the directory for '{_filePath}'.");
        Directory.CreateDirectory(directory);
        var temporaryPath = $"{_filePath}.{Guid.NewGuid():N}.tmp";
        try
        {
            using (var stream = new FileStream(temporaryPath, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                JsonSerializer.Serialize(stream, new ProjectLinksMode(mode), JsonOptions);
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
