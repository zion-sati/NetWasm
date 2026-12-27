// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.FastEdits.Checks;
using NetWasm.FastEdits.Compilation;
using NetWasm.FastEdits.Edits;

namespace NetWasm.FastEdits.Tests.Checks;

public sealed class GeneratorCheckerTests : IDisposable
{
    private readonly TestFolder _folder = new();

    public void Dispose() => _folder.Dispose();

    // Roslyn does not see that the generator would do something else the second time, as after a change of a file that it reads.
    [Theory]
    [InlineData("""output.AddSource("g.cs", "class G { }");""", null)]
    [InlineData("""output.AddSource("g.cs", $"// {run}");""", "A generator makes another g.cs in a build.")]
    [InlineData("""output.AddSource($"g{run}.cs", "");""", "A generator makes another g0.cs in a build.")]
    [InlineData("""for (var i = 0; i <= run; i++) output.AddSource($"g{i}.cs", "");""", "The generators add other files in a build.")]
    public void FindsFilesThatABuildWouldNotHave(string output, string? reason)
    {
        var project = Edited(output);

        var failure = Record.Exception(() => new GeneratorChecker().Check(State(project), TestContext.Current.CancellationToken));

        if (reason is null) Assert.Null(failure);
        else Assert.Equal(reason, Assert.IsType<NoFastEditsException>(failure).Message);
    }

    [Fact]
    public async Task ItCanBeStopped()
    {
        var project = Edited("""output.AddSource("g.cs", "class G { }");""");
        using var stop = new CancellationTokenSource();
        await stop.CancelAsync();

        Assert.ThrowsAny<OperationCanceledException>(() => new GeneratorChecker().Check(State(project), stop.Token));
    }

    [Fact]
    public void NeedsAState() => Assert.Throws<ArgumentNullException>("state", static () => new GeneratorChecker().Check(null!, TestContext.Current.CancellationToken));

    private static SessionState State(LoadedProject project) => new(null!, null!, null!, null, new(project, null!), null!);

    // After its generators ran once.
    private LoadedProject Edited(string output)
    {
        _folder.WriteLibrary("Generator.dll", $$"""
            using Microsoft.CodeAnalysis;
            [Generator] public sealed class G : IIncrementalGenerator
            {
                private int _runs;
                public void Initialize(IncrementalGeneratorInitializationContext context) => context.RegisterSourceOutput(context.ParseOptionsProvider, (output, _) => { var run = _runs++; {{output}} });
            }
            """);
        _folder.Write("a.cs", "class C { }");
        return new GeneratorRunner().Run(_folder.Load(_folder.Arguments("/analyzer:Generator.dll", "a.cs"))).Project;
    }
}
