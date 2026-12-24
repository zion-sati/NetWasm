// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Hosting.Build.JavaScript;

namespace NetWasm.Hosting.Build.Tests;

public sealed class JavaScriptExportValidatorTests
{
    private readonly JavaScriptExportValidator _validator = new(new HashSet<string> { "then" }, new RejectsNamed("far"));

    [Fact]
    public void AcceptsDistinctExportsWithKnownTypes() =>
        _validator.Validate([new("add", ["i32"], "void", null), new("load", [], "string[]", "task"),
            new("store", [], "i32?", "value-task")]);

    public static TheoryData<WorkerJavaScriptExport> Invalid => new()
    {
        new WorkerJavaScriptExport(" ", [], "void", null),
        new WorkerJavaScriptExport("then", [], "void", null),
        new WorkerJavaScriptExport("first", [], "void", null),
        new WorkerJavaScriptExport("add", default, "void", null),
        new WorkerJavaScriptExport("add", [], "void", "later"),
        new WorkerJavaScriptExport("add", ["void"], "void", null),
        new WorkerJavaScriptExport("add", [], "decimal", null),
    };

    [Theory]
    [MemberData(nameof(Invalid))]
    public void RejectsANameOrTypeNoHostPublishes(WorkerJavaScriptExport export) =>
        Assert.Throws<InvalidTaskInputException>(() => _validator.Validate([new("first", [], "void", null), export]));

    [Fact]
    public void ReportsWhyTheHostCannotPassAValue()
    {
        var failure = Assert.Throws<JavaScriptExportRealmException>(() => _validator.Validate([new("far", [], "void", null)]));

        Assert.Equal("far away", failure.Message);
    }

    [Fact]
    public void OnlyAWorkerRefusesJavaScriptObjects()
    {
        WorkerJavaScriptExport[] exports =
            [new("take", ["object"], "void", null), new("takeAll", ["i32", "object[]"], "void", null), new("give", [], "object", null)];
        var worker = new WorkerUnsupportedJavaScriptExportDescriber();
        var page = new PageUnsupportedJavaScriptExportDescriber();

        Assert.All(exports, export => Assert.Contains($"'{export.Name}' passes a JSObject", worker.Describe(export)));
        Assert.All(exports, export => Assert.Null(page.Describe(export)));
        Assert.Null(worker.Describe(new("add", ["i32"], "string", null)));
    }

    [Fact]
    public void RejectsMissingInputs()
    {
        Assert.Throws<ArgumentNullException>(() => new JavaScriptExportValidator(null!, new RejectsNamed("far")));
        Assert.Throws<ArgumentNullException>(() => new JavaScriptExportValidator(new HashSet<string>(), null!));
        Assert.Throws<ArgumentNullException>(() => _validator.Validate([null!]));
    }

    [Fact]
    public void TheEntryWritersNeedTheirCollaborators()
    {
        var names = new WorkerJavaScriptExportParameterNamer();
        var declarer = new WorkerJavaScriptExportDeclarer(names);

        Assert.Throws<ArgumentNullException>(() => new PageEntryWriter(null!, _validator));
        Assert.Throws<ArgumentNullException>(() => new PageEntryWriter(declarer, null!));
        Assert.Throws<ArgumentNullException>(() => new WorkerEntryWriter(null!, declarer, _validator));
        Assert.Throws<ArgumentNullException>(() => new WorkerEntryWriter(names, null!, _validator));
        Assert.Throws<ArgumentNullException>(() => new WorkerEntryWriter(names, declarer, null!));
    }

    private sealed class RejectsNamed(string name) : IUnsupportedJavaScriptExportDescriber
    {
        public string? Describe(WorkerJavaScriptExport export) => export.Name == name ? $"{name} away" : null;
    }
}
