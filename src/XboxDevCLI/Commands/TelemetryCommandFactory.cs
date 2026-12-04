// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.CommandLine;
using System.Text.Json;
using System.Text.Json.Serialization;
using XboxDevCLI.CommandLine;
using XboxDevCLI.Output;
using XboxDevCLI.Telemetry;
using XboxDevCLI.Terminal;

namespace XboxDevCLI.Commands;

internal static class TelemetryCommandFactory
{
    // The command's own payload, so the property paths are literal rather than nameof against a
    // generated model.
    private const string BranchProperty = "branch";
    private const string TelemetryProperty = "telemetry";
    private const string SavedProperty = "saved";

    private static readonly JsonSerializerOptions ResponseOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    /// <summary>
    /// The command's result. <see cref="Saved"/> is written only when the command changed the
    /// selection, so a show and a change render differently from the same view.
    /// </summary>
    private sealed record TelemetryResult(string Branch, string Telemetry, bool? Saved);

    internal static Command Create(TelemetryStateStore? store = null)
    {
        store ??= new TelemetryStateStore();
        var command = new Command("telemetry", "Show or change the telemetry branch this CLI collects with");
        var branchArgument = new Argument<string?>("branch")
        {
            Description = "The telemetry branch to select. 'removed', the default, collects nothing.",
            Arity = ArgumentArity.ZeroOrOne,
        };
        command.Arguments.Add(branchArgument);
        command.WithMetadata(new CommandMetadata(
            Category: HelpCategory.Support,
            Safety: CommandSafety.LocalState,
            Scope: "This machine's CLI state: telemetry.json in the CLI state directory. No sign-in or title ID is required.",
            Output: "The selected branch and whether telemetry is enabled, a row each; a change names what it saved. "
                + "--output json writes the same as JSON, and --output table is refused.",
            SafetyDetails: "Writes only the telemetry selection on this machine. It changes no service and collects nothing.",
            Examples: ["xbox telemetry", "xbox telemetry removed", "xbox telemetry main"],
            LearnMore: [ProjectLinks.TelemetryPolicy],
            Terminal: TerminalView.Rows(Rows)));
        command.SetAction(async (ParseResult parseResult, CancellationToken cancellationToken) =>
        {
            cancellationToken.ThrowIfCancellationRequested();
            var output = OutputOptions.From(parseResult);
            if (output.IsTable)
            {
                ErrorWriter.WriteMessage(Program.TableUnavailableMessage, Console.Error);
                return 1;
            }

            var branch = parseResult.GetValue(branchArgument)?.Trim();
            string selected;
            bool? saved = null;
            if (string.IsNullOrEmpty(branch))
            {
                selected = store.Read();
            }
            else
            {
                store.Save(branch);
                selected = branch;
                saved = !string.Equals(branch, TelemetryStateStore.DefaultBranch, StringComparison.Ordinal);
            }

            var response = JsonSerializer.Serialize(
                new TelemetryResult(
                    selected,
                    saved == false || (saved is null && selected == TelemetryStateStore.DefaultBranch)
                        ? "disabled"
                        : "enabled",
                    saved),
                ResponseOptions);
            ResultWriter.Write(response, output, Console.Out, Console.Error, envelope: false);
            return 0;
        });
        return command.Requires(CommandRequirement.None);
    }

    private static IEnumerable<StatusRow> Rows(TerminalContext context)
    {
        var branch = Text(context.Field(BranchProperty));
        var telemetry = Text(context.Field(TelemetryProperty));
        return context.Field(SavedProperty) is { } saved && saved.ValueKind == JsonValueKind.True
            ? [StatusRow.Done("Saved", branch, Line.Plain("takes effect from the next run")), StatusRow.Field("Telemetry", telemetry)]
            : [StatusRow.Field("Branch", branch), StatusRow.Field("Telemetry", telemetry)];
    }

    private static Line Text(JsonElement? value) =>
        value is { } present && present.ValueKind is not (JsonValueKind.Null or JsonValueKind.Undefined)
            ? TerminalValues.Text(present)
            : TerminalValues.Missing;
}
