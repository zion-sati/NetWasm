// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Reflection;
using Microsoft.Build.Exceptions;
using Microsoft.Build.Framework;
using NetWasm.FastEdits.MsBuild;
using NetWasm.FastEdits.Projects;
using NetWasm.FastEdits.Tests.Projects;

namespace NetWasm.FastEdits.Tests.MsBuild;

public sealed class NetWasmViewProjectTaskTests : IProjectViewer
{
    private Exception? _failure;

    static NetWasmViewProjectTaskTests() => MSBuildFolder.Use();

    // The one member of MSBuild that the task uses.
    public class Engine : DispatchProxy
    {
        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args) =>
            targetMethod!.Name == nameof(IBuildEngine6.GetGlobalProperties) ? new Dictionary<string, string> { ["Configuration"] = "Debug" } : throw new NotSupportedException(targetMethod.Name);
    }

    ProjectView IProjectViewer.View(string project, IReadOnlyDictionary<string, string> properties)
    {
        Assert.Equal((Path.GetFullPath("App.csproj"), "Debug"), (project, properties["Configuration"]));
        return _failure is { } failure ? throw failure : new(["a.props"], ["/app"], ["a.cs"], "It does");
    }

    private static NetWasmViewProjectTask Fill(NetWasmViewProjectTask task)
    {
        (task.BuildEngine, task.Project) = (DispatchProxy.Create<IBuildEngine6, Engine>(), "App.csproj");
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
