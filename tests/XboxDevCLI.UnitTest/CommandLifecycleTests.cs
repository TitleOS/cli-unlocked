// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.CommandLine;
using XboxDevCLI.CommandLine;
using Xunit;

namespace XboxDevCLI.UnitTest;

[Collection("ConsoleRedirect")]
public class CommandLifecycleTests
{
    [Fact]
    public void Metadata_DefaultsToExperimentalCompatibility()
    {
        // Every command in this build is marked Experimental unless it explicitly declares Stable.
        Assert.Equal(CommandStage.Experimental, new CommandMetadata().Stage);
        var command = new Command("example");
        Assert.Equal(CommandStage.Experimental, CommandMetadataRegistry.GetMetadata(command).Stage);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Stage_PreservesAvailabilityAliasesOutputAndExitCode(bool experimental)
    {
        var metadata = new CommandMetadata(
            Stage: experimental ? CommandStage.Experimental : CommandStage.Stable,
            Output: "Example JSON result.");
        // The root gets the same stage so the root help's own listing matches the command under it.
        var root = new RootCommand();
        root.WithMetadata(new CommandMetadata(Stage: metadata.Stage));
        var command = new Command("game", "Example command").WithMetadata(metadata);
        command.Aliases.Add("example");
        command.SetAction(result =>
        {
            result.InvocationConfiguration.Output.WriteLine("""{"result":"ok"}""");
            return 7;
        });
        root.Subcommands.Add(command);
        CommandLineExperience.ConfigureHelp(root, "xbox");
        Assert.Equal(metadata, CommandMetadataRegistry.GetMetadata(command));
        foreach (var name in new[] { "game", "example" })
        {
            using var stdout = new StringWriter();
            using var stderr = new StringWriter();
            var parsed = root.Parse([name], Program.NoResponseFileConfig);
            Assert.Empty(parsed.Errors);
            Assert.Equal(7, await parsed.InvokeAsync(new()
            {
                Output = stdout,
                Error = stderr,
            }));
            Assert.Equal("""{"result":"ok"}""" + Environment.NewLine, stdout.ToString());
            Assert.Empty(stderr.ToString());
        }

        using var help = new StringWriter();
        CommandHelpWriter.WriteRoot(help, root, "xbox");
        // The root help also lists the built-in help command, which is Experimental like
        // everything else in this build; assert the example command's own row.
        var gameRow = help.ToString().Split(Environment.NewLine)
            .Single(line => line.TrimStart().StartsWith("game:", StringComparison.Ordinal));
        Assert.Equal(experimental, gameRow.EndsWith("[Experimental]", StringComparison.Ordinal));
        Assert.DoesNotContain("[Stable]", help.ToString());
        string? expectedHelp = null;
        foreach (var args in new[] { new[] { "game", "--help" }, new[] { "example", "--help" },
                     new[] { "help", "game" }, new[] { "help", "example" } })
        {
            using var stdout = new StringWriter();
            using var stderr = new StringWriter();
            Assert.Equal(0, await root.Parse(args, Program.NoResponseFileConfig).InvokeAsync(new()
            {
                Output = stdout,
                Error = stderr,
            }));
            expectedHelp ??= stdout.ToString();
            Assert.Equal(expectedHelp, stdout.ToString());
            Assert.Empty(stderr.ToString());
            Assert.Equal(experimental, stdout.ToString().Contains("EXPERIMENTAL", StringComparison.Ordinal));
            if (experimental)
            {
                Assert.Contains("may change or be removed", stdout.ToString());
            }
        }
    }

    [Fact]
    public void Help_LabelsCommandsExperimentalUnlessStable()
    {
        var root = new RootCommand();
        var group = new Command("group", "Structural group");
        var parent = new Command("parent", "Executable group")
            .WithMetadata(new CommandMetadata(Stage: CommandStage.Stable));
        parent.SetAction(_ => { });
        var child = new Command("child", "Defaults to Experimental");
        child.SetAction(_ => { });
        var experimental = new Command("experimental", "Explicitly Experimental child")
            .WithMetadata(new CommandMetadata(Stage: CommandStage.Experimental));
        experimental.SetAction(_ => { });
        parent.Subcommands.Add(child);
        group.Subcommands.Add(parent);
        group.Subcommands.Add(experimental);
        root.Subcommands.Add(group);
        CommandLineExperience.ConfigureHelp(root, "xbox");

        foreach (var command in new Command[] { root, group, parent, child, experimental })
        {
            using var writer = new StringWriter();
            CommandHelpWriter.Write(writer, root, command, "xbox", width: 200);
            var output = writer.ToString();
            // Every command without an explicit Stable metadata is Experimental, and a Stable
            // command under an Experimental ancestor inherits the label. The root help lists
            // commands but writes no section of its own.
            Assert.Equal(command != root,
                output.Contains("EXPERIMENTAL" + Environment.NewLine, StringComparison.Ordinal));
            if (command == group)
            {
                Assert.Contains("Executable group [Experimental]", output);
                Assert.Contains("Explicitly Experimental child [Experimental]", output);
            }
            Assert.DoesNotContain("[Stable]", output);
        }
        Assert.Empty(root.Parse(["group", "parent", "child"], Program.NoResponseFileConfig).Errors);
    }

    [Fact]
    public async Task XboxLiveRegistration_LabelsTheFamilyAndPreservesOtherCommands()
    {
        var root = Program.BuildRootCommand();
        var xboxLive = root.Subcommands.Single(command => command.Name == "xbl");
        Assert.Equal(CommandStage.Experimental, CommandMetadataRegistry.GetMetadata(xboxLive).Stage);
        Assert.Equal(HelpCategory.Core, CommandMetadataRegistry.GetMetadata(xboxLive).Category);
        using var rootHelp = new StringWriter();
        CommandHelpWriter.WriteRoot(rootHelp, root, "xbox", width: 200);
        Assert.Contains("Manage XBOX services configuration [Experimental]", rootHelp.ToString());

        foreach (var path in new[] { "", "config list", "config status", "config diff", "config history", "config download", "config save", "config restore",
                     "config publish", "schema list", "schema get", "schema download" })
        {
            var segments = new[] { "xbl" }.Concat(path.Split(' ', StringSplitOptions.RemoveEmptyEntries)).ToArray();
            using var output = new StringWriter();
            using var error = new StringWriter();
            var parsed = root.Parse([.. segments, "--help"], Program.NoResponseFileConfig);
            Assert.Equal(0, await parsed.InvokeAsync(new() { Output = output, Error = error }));
            Assert.Contains("EXPERIMENTAL" + Environment.NewLine, output.ToString());
            Assert.Empty(error.ToString());
        }
        foreach (var path in new[] { new[] { "auth", "status" }, new[] { "playfab", "api" },
                     new[] { "game", "list" }, new[] { "sandbox", "list" }, new[] { "info" } })
        {
            Assert.True(CommandPath.TryResolve(root, path, out var command, out _, out _));
            using var output = new StringWriter();
            CommandHelpWriter.Write(output, root, command, "xbox");
            // Every command in this build is Experimental, so the rest of the surface is labeled too.
            Assert.Contains("EXPERIMENTAL" + Environment.NewLine, output.ToString());
        }
    }

    [Fact]
    public void PlayFabRegistration_LabelsEveryFamilyExperimental()
    {
        var root = Program.BuildRootCommand();
        var playFab = root.Subcommands.Single(command => command.Name == "playfab");
        // Every command in this build is Experimental, so the surface and all its families are.
        Assert.Equal(CommandStage.Experimental, CommandMetadataRegistry.GetMetadata(playFab).Stage);
        Assert.All(playFab.Subcommands, family =>
            Assert.Equal(CommandStage.Experimental, CommandMetadataRegistry.GetMetadata(family).Stage));

        using var playFabHelp = new StringWriter();
        CommandHelpWriter.Write(playFabHelp, root, playFab, "xbox", width: 400);
        Assert.Contains("EXPERIMENTAL" + Environment.NewLine, playFabHelp.ToString());

        foreach (var family in playFab.Subcommands)
        {
            var familyRow = playFabHelp.ToString().Split(Environment.NewLine)
                .Single(line => line.TrimStart().StartsWith(family.Name + ":", StringComparison.Ordinal));
            Assert.True(
                familyRow.EndsWith("[Experimental]", StringComparison.Ordinal),
                $"Help row for '{family.Name}' should be labeled Experimental.");

            foreach (var command in SelfAndDescendants(family))
            {
                using var output = new StringWriter();
                CommandHelpWriter.Write(output, root, command, "xbox", width: 400);
                Assert.True(
                    output.ToString().Contains("EXPERIMENTAL" + Environment.NewLine, StringComparison.Ordinal),
                    $"Help for '{command.Name}' under '{family.Name}' should be labeled Experimental.");
            }
        }
    }

    private static IEnumerable<Command> SelfAndDescendants(Command command) =>
        command.Subcommands.SelectMany(SelfAndDescendants).Prepend(command);
}
