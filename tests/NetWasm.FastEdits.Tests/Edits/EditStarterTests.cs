// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.FastEdits.Compilation;
using NetWasm.FastEdits.Diagnostics;
using NetWasm.FastEdits.Edits;
using NetWasm.FastEdits.Files;

namespace NetWasm.FastEdits.Tests.Edits;

public sealed class EditStarterTests : IDisposable
{
    private readonly TestFolder _folder = new();
    private readonly ProjectSources _sources;

    public EditStarterTests()
    {
        _folder.WriteLibrary("Generator.dll", """
            using Microsoft.CodeAnalysis;
            [Generator] public sealed class G : IIncrementalGenerator
            {
                public void Initialize(IncrementalGeneratorInitializationContext context) => context.RegisterSourceOutput(context.CompilationProvider, static (output, _) => output.AddSource("g.cs", "class G { }"));
            }
            """);
        _folder.Write("a.cs", "class C { }");
        _sources = new(_folder.Load(_folder.Arguments("/analyzer:Generator.dll", "a.cs")), ImmutableDictionary<string, SourceState>.Empty);
    }

    public void Dispose() => _folder.Dispose();

    // The next edit then runs again only what it changes.
    [Fact]
    public async Task TheGeneratorsKeepWhatTheyDid()
    {
        Assert.Empty(_sources.Project.Generators.GetRunResult().GeneratedTrees);

        var edit = await Start(new EditFinder());

        Assert.Single(edit.Sources.Project.Generators.GetRunResult().GeneratedTrees);
        Assert.False((await edit.Findings).HasErrors);
    }

    [Fact]
    public async Task TheOutputDoesNotWaitForTheAnalyzers()
    {
        var slow = new Slow();

        var edit = await Start(slow);

        Assert.False(edit.Output.Assembly.IsEmpty);
        Assert.False(edit.Findings.IsCompleted);
        slow.End.SetResult(new([]));
        Assert.Empty((await edit.Findings).Shown);
    }

    private Task<StartedEdit> Start(IEditFinder finder) =>
        new EditStarter(new GeneratorRunner(), new AssemblyEmitter(new Win32ResourceFactory(), new SourceTextReader()), finder).StartAsync(_sources, TestContext.Current.CancellationToken);

    private sealed class Slow : IEditFinder
    {
        public TaskCompletionSource<EditFindings> End { get; } = new();

        public Task<EditFindings> FindAsync(GeneratedProject project, Task<EmittedAssembly> emitted, CancellationToken cancellationToken) => End.Task;
    }
}
