// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Reflection;
using System.Xml.Linq;
using Microsoft.Build.Framework;
using NetWasm.Compiler.Tasks.MsBuild;

namespace NetWasm.Compiler.Tasks.Tests.MsBuild;

// MSBuild checks a task invocation's parameters only when the target runs, so a property renamed or an [Output]
// attribute moved in a task fails only the builds that reach that target. Every invocation of this assembly's tasks in
// the targets that ship with it is checked here instead: each attribute names a settable input, each Output a property
// marked [Output].
public sealed class TaskInvocationContractTests
{
    private static readonly HashSet<string> ElementAttributes =
        new(["Condition", "ContinueOnError", "MSBuildRuntime", "MSBuildArchitecture"], StringComparer.Ordinal);

    private static readonly string[] TargetsFiles = ["NetWasm.Compiler.Tasks.targets", "NetWasm.Toolchain.targets"];

    [Theory]
    [InlineData("NetWasm.Compiler.Tasks.targets")]
    [InlineData("NetWasm.Toolchain.targets")]
    public void EveryInvocationNamesInputsAndOutputsTheTaskHas(string file)
    {
        var tasks = typeof(NetWasmLinkRawModuleTask).Assembly.GetTypes()
            .Where(type => type.IsClass && !type.IsAbstract && typeof(ITask).IsAssignableFrom(type))
            .ToDictionary(type => type.Name, StringComparer.Ordinal);
        var document = XDocument.Load(Path.Combine(AppContext.BaseDirectory, "IntegrationAssets", file));
        var invocations = document.Descendants()
            .Where(element => element.Parent?.Name.LocalName == "Target" && tasks.ContainsKey(element.Name.LocalName))
            .ToArray();
        Assert.NotEmpty(invocations);

        var faults = new List<string>();
        foreach (var invocation in invocations)
        {
            var task = tasks[invocation.Name.LocalName];
            foreach (var attribute in invocation.Attributes().Where(item => !ElementAttributes.Contains(item.Name.LocalName)))
            {
                var property = task.GetProperty(attribute.Name.LocalName, BindingFlags.Public | BindingFlags.Instance);
                if (property?.SetMethod is not { IsPublic: true })
                {
                    faults.Add($"{task.Name}.{attribute.Name.LocalName} is not a settable input");
                }
            }
            foreach (var output in invocation.Elements().Where(item => item.Name.LocalName == "Output"))
            {
                var name = (string?)output.Attribute("TaskParameter") ?? string.Empty;
                var property = task.GetProperty(name, BindingFlags.Public | BindingFlags.Instance);
                if (property?.GetCustomAttribute<OutputAttribute>() is null)
                {
                    faults.Add($"{task.Name}.{name} is not marked [Output]");
                }
            }
        }
        Assert.Empty(faults);
    }

    [Fact]
    public void TheLinkAndThePieceReaderAreAmongTheInvocationsChecked()
    {
        var names = TargetsFiles
            .SelectMany(file => XDocument.Load(Path.Combine(AppContext.BaseDirectory, "IntegrationAssets", file)).Descendants())
            .Select(element => element.Name.LocalName)
            .ToHashSet(StringComparer.Ordinal);
        Assert.Contains(nameof(NetWasmLinkRawModuleTask), names);
        Assert.Contains(nameof(NetWasmReadLazyPiecesTask), names);
    }
}
