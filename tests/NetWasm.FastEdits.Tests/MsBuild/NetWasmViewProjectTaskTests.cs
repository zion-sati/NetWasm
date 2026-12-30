// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Reflection;
using Microsoft.Build.Exceptions;
using Microsoft.Build.Framework;
using NetWasm.FastEdits.MsBuild;
using NetWasm.FastEdits.Projects;
using NetWasm.FastEdits.Tests.Projects;

namespace NetWasm.FastEdits.Tests.MsBuild;

public sealed class NetWasmViewProjectTaskTests : IProjectViewer
{
    private readonly Dictionary<string, string> _properties = new() { ["Configuration"] = "Debug", ["Text"] = "a%3Bb" };
    private Exception? _failure;
    private ConditionFiles _conditions = new(["/app/none.cs"], ["/app/sub"], AreAll: true);

    static NetWasmViewProjectTaskTests() => MSBuildFolder.Use();

    // The one member of MSBuild that the task uses.
    public class Engine : DispatchProxy
    {
        public Dictionary<string, string> Properties { get; set; } = [];

        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args) =>
            targetMethod!.Name == nameof(IBuildEngine6.GetGlobalProperties) ? Properties : throw new NotSupportedException(targetMethod.Name);
    }

    ProjectView IProjectViewer.View(string project, IReadOnlyDictionary<string, string> properties)
    {
        Assert.Equal((Path.GetFullPath("App.csproj"), "Debug"), (project, properties["Configuration"]));
        return _failure is { } failure ? throw failure : new(["a.props"], ["/app"], ["a.cs"], "It does", _conditions, ["/app/none.cs"]);
    }

    private NetWasmViewProjectTask Fill(NetWasmViewProjectTask task)
    {
        var engine = DispatchProxy.Create<IBuildEngine6, Engine>();
        ((Engine)(object)engine).Properties = _properties;
        (task.BuildEngine, task.Project) = (engine, "App.csproj");
        return task;
    }

    [Fact]
    public void GivesTheBuildWhatItFound()
    {
        var task = Fill(new(this));

        Assert.True(task.Execute());

        Assert.Equal("a.props", Assert.Single(task.Files).ItemSpec);
        Assert.Equal("/app", Assert.Single(task.Folders).ItemSpec);
        Assert.Equal("a.cs", Assert.Single(task.Compiled).ItemSpec);
        Assert.Equal("It does", task.Obstacle);
        Assert.True(task.TakesNewFiles);
        Assert.Equal("/app/none.cs", Assert.Single(task.Missing).ItemSpec);
        Assert.Equal("/app/sub", Assert.Single(task.Found).ItemSpec);
        Assert.Equal([("Configuration", "Debug"), ("Text", "a%3Bb")], task.Properties.Select(static property => (property.ItemSpec, property.GetMetadata("Value"))));
    }

    [Theory]
    [InlineData(true, "a")]
    [InlineData(false, "a \"b\"")]
    public void SaysWhereANewFileNeedsABuild(bool isUnknown, string text)
    {
        if (isUnknown) _conditions = _conditions with { AreAll = false };
        _properties["Text"] = text;
        var task = Fill(new(this));

        Assert.True(task.Execute());

        Assert.False(task.TakesNewFiles);
        Assert.Equal("/app/none.cs", Assert.Single(task.Missing).ItemSpec);
        Assert.Equal("a.cs", Assert.Single(task.Compiled).ItemSpec);
        Assert.Empty(task.Properties);
    }

    public static TheoryData<Exception> Failures() => [new InvalidProjectFileException("denied"), new IOException("denied"), new UnauthorizedAccessException("denied"), new System.Xml.XmlException("denied")];

    [Theory]
    [MemberData(nameof(Failures))]
    public void WhatGoesWrongKeepsTheProjectFromHavingEdits(Exception failure)
    {
        _failure = failure;
        var task = Fill(new(this));

        Assert.True(task.Execute());

        Assert.StartsWith("denied", task.Obstacle, StringComparison.Ordinal);
    }

    // With the services a build has.
    [Fact]
    public void ReadsAProject()
    {
        using var folder = new TestFolder();
        var task = Fill(new());
        // MSBuild takes %41 for the letter A.
        task.Project = folder.Write("50%41/App.csproj", "<Project />");

        Assert.True(task.Execute());

        Assert.Equal((task.Project, Path.GetDirectoryName(task.Project), ""), (Assert.Single(task.Files).ItemSpec, Assert.Single(task.Folders).ItemSpec, task.Obstacle));
        Assert.Empty(task.Compiled);
        Assert.Throws<ArgumentNullException>("projects", () => new NetWasmViewProjectTask(null!));
    }
}
