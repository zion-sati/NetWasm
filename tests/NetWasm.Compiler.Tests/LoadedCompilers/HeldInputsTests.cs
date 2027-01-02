// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.LoadedCompilers;
using NetWasm.Compiler.Metadata.Inputs;
using NetWasm.Compiler.Pipeline;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;
using NetWasm.Compiler.Tests.Pipeline.ModuleEmission;
using NetWasm.Compiler.Tests.Pipeline.Stages;
using NetWasm.Compiler.Wasm.Units;
using NetWasm.Extensions.DependencyInjection;

namespace NetWasm.Compiler.Tests.LoadedCompilers;

public sealed class HeldInputsTests
{
    private static readonly LastCompilationInputs Kept = Of("units");
    private static readonly LastCompilationInputs OnTheDisk = Of("units");

    [Fact]
    public void TheInputsKeptLastAreHeld()
    {
        var held = new HeldInputs { Last = Of("units") };
        var isGone = true;
        var committer = new HoldingCompilationInputCommitter(EmissionFixtures.Fake<ICompilationInputCommitter>((_, arguments) =>
        {
            Assert.Equal([Kept, "report"], arguments!);
            Assert.Null(held.Last);
            return isGone ? throw new IOException() : null;
        }), held);

        Assert.Throws<IOException>(() => committer.Commit(Kept, "report"));
        Assert.Null(held.Last);

        isGone = false;
        committer.Commit(Kept, "report");
        Assert.Same(Kept, held.Last);
    }

    // Those of a compile that is not kept go with it.
    [Fact]
    public void TheAssembliesOfTheCompileKeptLastAreHeld()
    {
        var (before, assemblies) = (new HeldAssemblies(), new HeldAssemblies());
        var slot = new HeldCompileSlot { Assemblies = before };
        var isGone = true;
        var committer = new HoldingAssemblyCommitter(EmissionFixtures.Fake<ICompilationInputCommitter>((_, arguments) =>
        {
            Assert.Equal([Kept, "report"], arguments!);
            return isGone ? throw new IOException() : null;
        }), slot, assemblies);

        Assert.Throws<IOException>(() => committer.Commit(Kept, "report"));
        Assert.Same(before, slot.Assemblies);

        isGone = false;
        committer.Commit(Kept, "report");
        Assert.Same(assemblies, slot.Assemblies);
    }

    [Fact]
    public void HeldInputsAreUsedWhileTheirCompileIsTheOneOnTheDisk()
    {
        Assert.Same(Kept, Load(new() { Last = Kept }, "units", Kept.Compile, isRead: false));
        Assert.Same(OnTheDisk, Load(new(), "units", Kept.Compile, isRead: true));
    }

    // They would never be read again.
    [Fact]
    public void InputsOfAnotherCompileAreLetGo()
    {
        foreach (var (directory, compile) in new[] { ("units", OnTheDisk.Compile), ("units", (Guid?)null), ("others", Kept.Compile) })
        {
            var held = new HeldInputs { Last = Kept };
            Assert.Same(OnTheDisk, Load(held, directory, compile, isRead: true));
            Assert.Null(held.Last);
        }
    }

    // An edit that adds a function moves others, so the bytes tell it.
    [Fact]
    public void FunctionIndicesAreDecodedWhenTheirBytesChange()
    {
        var slot = new HeldCompileSlot();
        List<byte[]> decoded = [];
        var reader = new CarriedFunctionIndexReader(slot, EmissionFixtures.Fake<IKeptFunctionIndexReader>((_, arguments) =>
        {
            decoded.Add(((UnitKeptCompile)arguments![0]!).FunctionIndices);
            return UnitFunctionIndices.Read(decoded[^1]);
        }));

        var first = reader.Read(Indices("a", 1));
        Assert.Equal(1, first.Functions["a"]);
        var same = Indices("a", 1);
        Assert.Same(first, reader.Read(same));
        Assert.Same(same.FunctionIndices, slot.Functions!.Bytes);
        Assert.Single(decoded);

        Assert.Equal(2, reader.Read(Indices("a", 2)).Functions["a"]);
        Assert.Equal(1, reader.Read(Indices("a", 1)).Functions["a"]);
        Assert.Equal(3, decoded.Count);
    }

    [Fact]
    public void TheLoadedCompilerHoldsWhatItKeeps()
    {
        using var served = new ServiceCollection().AddServedEdits(StageFixtures.Silent<IProjectFilesGuard>()).AddHeldInputs(new(), new()).AddNetWasmCompiler().BuildServiceProvider();
        using var ahead = new ServiceCollection().AddNetWasmCompiler().AddHeldCompileReader(new()).BuildServiceProvider();
        using var other = new ServiceCollection().AddNetWasmCompiler().BuildServiceProvider();

        Assert.IsType<HoldingAssemblyCommitter>(served.GetRequiredService<ICompilationInputCommitter>());
        Assert.IsType<HeldInputLoader>(ahead.GetRequiredService<ICompilationInputLoader>());
        Assert.IsType<CarriedFunctionIndexReader>(ahead.GetRequiredService<IKeptFunctionIndexReader>());
        Assert.IsType<CompilationInputCommitter>(other.GetRequiredService<ICompilationInputCommitter>());
        Assert.IsType<CompilationInputLoader>(other.GetRequiredService<ICompilationInputLoader>());
    }

    [Fact]
    public void NeedsItsInputs()
    {
        var services = new ServiceCollection();
        var committer = StageFixtures.Silent<ICompilationInputCommitter>();
        var loader = StageFixtures.Silent<ICompilationInputLoader>();
        var ids = StageFixtures.Silent<IKeptCompileIdReader>();
        var functions = StageFixtures.Silent<IKeptFunctionIndexReader>();
        Assert.Throws<ArgumentNullException>("files", () => new HoldingCompilationInputCommitter(null!, new()));
        Assert.Throws<ArgumentNullException>("held", () => new HoldingCompilationInputCommitter(committer, null!));
        Assert.Throws<ArgumentNullException>("held", () => new HeldInputLoader(null!, loader, ids));
        Assert.Throws<ArgumentNullException>("files", () => new HeldInputLoader(new(), null!, ids));
        Assert.Throws<ArgumentNullException>("ids", () => new HeldInputLoader(new(), loader, null!));
        Assert.Throws<ArgumentNullException>("slot", () => new CarriedFunctionIndexReader(null!, functions));
        Assert.Throws<ArgumentNullException>("decoder", () => new CarriedFunctionIndexReader(new(), null!));
        Assert.Throws<ArgumentNullException>("kept", () => new CarriedFunctionIndexReader(new(), functions).Read(null!));
        Assert.Throws<ArgumentNullException>("files", () => new CompilationInputCommitter(null!));
        Assert.Throws<ArgumentNullException>("inputs", () => new CompilationInputCommitter(StageFixtures.Silent<IUnitInputsCommitter>()).Commit(null!, ""));
        Assert.Throws<ArgumentNullException>("services", () => ((IServiceCollection)null!).AddHeldInputs(new(), new()));
        Assert.Throws<ArgumentNullException>("slot", () => services.AddHeldInputs(null!, new()));
        Assert.Throws<ArgumentNullException>("assemblies", () => services.AddHeldInputs(new(), null!));
        Assert.Throws<ArgumentNullException>("files", () => new HoldingAssemblyCommitter(null!, new(), new()));
        Assert.Throws<ArgumentNullException>("slot", () => new HoldingAssemblyCommitter(committer, null!, new()));
        Assert.Throws<ArgumentNullException>("assemblies", () => new HoldingAssemblyCommitter(committer, new(), null!));
    }

    private static LastCompilationInputs? Load(HeldInputs held, string directory, Guid? compile, bool isRead)
    {
        List<object?> read = [];
        var loader = new HeldInputLoader(held, EmissionFixtures.Fake<ICompilationInputLoader>((_, arguments) =>
        {
            read.Add(arguments![0]);
            return OnTheDisk;
        }), EmissionFixtures.Fake<IKeptCompileIdReader>((_, arguments) =>
        {
            Assert.Equal(directory, arguments![0]);
            return compile;
        }));
        var inputs = loader.Load(directory);
        Assert.Equal(isRead ? [directory] : [], read);
        return inputs;
    }

    private static LastCompilationInputs Of(string directory) => new(directory, CompilationInputs.Empty) { Compile = Guid.NewGuid() };

    private static UnitKeptCompile Indices(string function, int index) => new([1], UnitFunctionIndices.Write([new(function, index)], 0), [], []);
}
