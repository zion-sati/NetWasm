// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.FastEdits.Compilation;
using NetWasm.FastEdits.HandOvers;
using NetWasm.FastEdits.Outlines;
using NetWasm.FastEdits.Rewriting;
using NetWasm.FastEdits.Sessions;
using NetWasm.FastEdits.Tests.Rewriting;

namespace NetWasm.FastEdits.Tests.Sessions;

public sealed class BuiltAssemblyReaderTests : IXamlTaskRunner, IDisposable
{
    private static readonly AssemblyOutliner Outliner = new();
    private static readonly XamlTask Task = new("", [], []);

    private readonly TestFolder _folder = new();
    private readonly BuiltAssemblyReader _reader;
    private readonly EmittedAssembly _output;

    public BuiltAssemblyReaderTests()
    {
        _reader = new(this, Outliner, new RewrittenAssemblyReader(Outliner));
        _folder.Write("a.cs", RewriterSource.Program);
        _output = TestFolder.Emit(new GeneratorRunner().Run(_folder.Load(_folder.Arguments("/unsafe+", "/nowarn:CS0067", "a.cs"))));
    }

    public void Dispose() => _folder.Dispose();

    EmittedAssembly IXamlTaskRunner.Run(EditBuild build, XamlTask task, EmittedAssembly source, CancellationToken cancellationToken)
    {
        Assert.Same(Task, task);
        Assert.Same(_output, source);
        return TestStep.Run(source);
    }

    private RewrittenAssembly Read(XamlTask? task, EmittedAssembly built)
    {
        File.WriteAllBytes(Path.Combine(_folder.Root, "App.dll"), [.. built.Assembly]);
        File.WriteAllBytes(Path.Combine(_folder.Root, "App.pdb"), [.. built.Symbols]);
        return _reader.Read(Note(task), _output, TestContext.Current.CancellationToken);
    }

    private SessionNote Note(XamlTask? task) => new("one", null!, "", "", [], "", "", default, Path.Combine(_folder.Root, "App.dll"), task, null!, [], "", [], []);

    [Fact]
    public void WithoutAvaloniaItIsWhatTheCompilerWrote()
    {
        var built = Read(null, _output);

        Assert.Equal(_output.Assembly, built.Result.Assembly);
        Assert.Empty(built.Rewritten);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AStepThatWeDoNotKnowEndsFastEdits(bool changesAssembly)
    {
        var built = changesAssembly ? _output with { Assembly = _output.Assembly.Add(0) } : _output with { Symbols = _output.Symbols.Add(0) };

        Assert.Contains("later step", Assert.Throws<NoFastEditsException>(() => Read(null, built)).Message, StringComparison.Ordinal);
    }

    [Fact]
    public void WithAvaloniaItIsWhatItsStepMakesOfThat()
    {
        var step = TestStep.Run(_output);

        var built = Read(Task, step);

        Assert.Equal(step.Assembly, built.Result.Assembly);
        Assert.Contains(built.Rewritten, static name => name.StartsWith("CMain::Load`", StringComparison.Ordinal));
    }

    [Fact]
    public void AnotherStepThanAvaloniasEndsFastEdits()
    {
        Assert.EndsWith("Avalonia's step alone: the definitions.", Assert.Throws<NoFastEditsException>(() => Read(Task, _output)).Message, StringComparison.Ordinal);
    }

    [Fact]
    public void NeedsItsInputs()
    {
        Assert.Throws<ArgumentNullException>("note", () => _reader.Read(null!, _output, TestContext.Current.CancellationToken));
        Assert.Throws<ArgumentNullException>("output", () => _reader.Read(Note(null), null!, TestContext.Current.CancellationToken));
    }
}
