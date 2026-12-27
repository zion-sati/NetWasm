// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Metadata.Inputs;
using NetWasm.Compiler.Pipeline;
using NetWasm.Compiler.Tests.Pipeline.ModuleEmission;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Tests.Pipeline.Stages;

public sealed class LastCompilationInputReaderTests
{
    private static readonly CompilerOptions Options = EmissionFixtures.Options with { CompiledUnits = true, IntermediateOutputPath = "obj" };

    private static readonly Guid Compile = Guid.NewGuid();

    private readonly StageCapabilities _capabilities = new();

    // A compile that keeps no units has nothing to compare, so it reads nothing.
    [Fact]
    public void ACompileThatKeepsNoUnitsHasNone()
    {
        var reader = Reader(null);

        Assert.Null(reader.Read(Options with { CompiledUnits = false }));
        Assert.Null(reader.Read(Options with { DiagnosticTracePath = "trace.txt" }));
        Assert.Null(reader.Read(Options with { IntermediateOutputPath = null }));
        Assert.Null(reader.Read(Options with { Barebones = true }));
        Assert.Null(reader.Read(Options with { CodeSplitting = true }));
        Assert.Empty(_capabilities.Calls);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TheLastCompilesInputsAreReadOrNone(bool kept)
    {
        var inputs = new CompilationInputs([new("App", new(1, 2), null)]);

        var last = Reader(kept ? CompilationInputsFormat.Write(inputs) : null).Read(Options)!;

        Assert.Equal("obj", last.Directory);
        Assert.Equal(["obj"], _capabilities.ArgumentsOf<IUnitInputsLoader>());
        Assert.Equal(kept ? Compile : default, last.Compile);
        Assert.Equal(kept ? ["App"] : [], last.Inputs.Assemblies.Select(assembly => assembly.Name));
    }

    [Fact]
    public void NeedsItsInputs()
    {
        Assert.Throws<ArgumentNullException>("options", () => Reader(null).Read(null!));
        Assert.Throws<ArgumentNullException>("loader", () => new LastCompilationInputReader(null!));
        Assert.Throws<ArgumentNullException>("files", () => new CompilationInputLoader(null!));
    }

    private LastCompilationInputReader Reader(byte[]? kept) => new(new CompilationInputLoader(_capabilities.Of<IUnitInputsLoader>(kept is null ? null : new UnitKeptInputs(kept, Compile))));
}
