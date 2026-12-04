// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.CommandLine;
using System.Text.Json;
using System.Text.Json.Serialization;
using XboxDevCLI.CommandLine;
using XboxDevCLI.Output;
using XboxDevCLI.Terminal;

namespace XboxDevCLI.Commands;

internal static class DevLinksCommandFactory
{
    // The command's own payload, so the property paths are literal rather than nameof against a
    // generated model.
    private const string ModeProperty = "mode";
    private const string AvailableProperty = "developmentLinks";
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
    private sealed record DevLinksResult(string Mode, bool DevelopmentLinks, bool? Saved);

    internal static Command Create(ProjectLinksModeStore? store = null)
    {
        store ??= new ProjectLinksModeStore();
        var command = new Command("dev-links", "Show or change the web links this CLI prints and opens");
        var modeArgument = new Argument<string?>("mode")
        {
            Description = "The links to use: 'release' or 'development'. A build without a development "
                + "link set compiled in uses the release links whatever is selected.",
            Arity = ArgumentArity.ZeroOrOne,
        };
        command.Arguments.Add(modeArgument);
        command.WithMetadata(new CommandMetadata(
            Category: HelpCategory.Support,
            Safety: CommandSafety.LocalState,
            Scope: "This machine's CLI state: links.json in the CLI state directory. No sign-in or title ID is required.",
            Output: "The links the CLI uses and whether a development set is compiled in, a row each; a change names "
                + "what it saved. --output json writes the same as JSON, and --output table is refused.",
            SafetyDetails: "Writes only the link selection on this machine. It changes no service and sends no request.",
            Examples: ["xbox dev-links", "xbox dev-links release", "xbox dev-links development"],
            LearnMore: [ProjectLinks.Documentation],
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

            var mode = parseResult.GetValue(modeArgument)?.Trim().ToLowerInvariant();
            string? saved = null;
            if (!string.IsNullOrEmpty(mode))
            {
                if (mode is not (ProjectLinksModeStore.ReleaseMode or ProjectLinksModeStore.DevelopmentMode))
                {
                    ErrorWriter.WriteMessage(
                        "The link mode must be 'release' or 'development'.",
                        Console.Error);
                    return 1;
                }

                store.Save(mode);
                saved = mode;
            }

            var selection = saved ?? store.Read();
            // A build without a development set uses the release links however it is selected.
            var effective = selection == ProjectLinksModeStore.DevelopmentMode && ProjectLinks.DevelopmentSetAvailable
                ? ProjectLinksModeStore.DevelopmentMode
                : ProjectLinksModeStore.ReleaseMode;
            var response = JsonSerializer.Serialize(
                new DevLinksResult(effective, ProjectLinks.DevelopmentSetAvailable, saved is null ? null : true),
                ResponseOptions);
            ResultWriter.Write(response, output, Console.Out, Console.Error, envelope: false);
            return 0;
        });
        return command.Requires(CommandRequirement.None);
    }

    private static IEnumerable<StatusRow> Rows(TerminalContext context)
    {
        var mode = Text(context.Field(ModeProperty));
        var available = Text(context.Field(AvailableProperty));
        return context.Field(SavedProperty) is { } saved && saved.ValueKind == JsonValueKind.True
            ? [StatusRow.Done("Saved", mode, Line.Plain("used from now on")), StatusRow.Field("Development links", available)]
            : [StatusRow.Field("Links", mode), StatusRow.Field("Development links", available)];
    }

    private static Line Text(JsonElement? value) =>
        value is { } present && present.ValueKind is not (JsonValueKind.Null or JsonValueKind.Undefined)
            ? TerminalValues.Text(present)
            : TerminalValues.Missing;
}
