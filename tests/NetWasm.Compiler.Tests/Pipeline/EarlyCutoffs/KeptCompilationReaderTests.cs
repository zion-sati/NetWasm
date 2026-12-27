// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Pipeline;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;
using NetWasm.Compiler.Tests.Pipeline.ModuleEmission;
using NetWasm.Compiler.Tests.Pipeline.Stages;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs;

public sealed class KeptCompilationReaderTests
{
    private static readonly byte[] Facts = new KeptCompilationFacts("these options", 96, StageFixtures.Manifest, [], [], 0x06000001, false, null, null).In(new([], [], [], [])).Facts;

    // Each thing the cutoff needs of the last compile, missing or different in turn, says so.
    [Theory]
    [InlineData(false, true, "these options", "no compile was kept")]
    [InlineData(true, false, "these options", "the last compile kept no facts")]
    [InlineData(true, true, "others", "the last compile ran with other options")]
    [InlineData(true, true, "these options", "the last compile's plans cannot be replayed")]
    [InlineData(true, true, "these options", "the last compile kept no function indices", 0x06000001, false)]
    [InlineData(true, true, "these options", "the program has another entry point", 0x06000002)]
    [InlineData(true, true, "these options", "the program has another entry point", 0)]
    public void SaysWhatTheLastCompileLacks(bool wasKept, bool hasFacts, string options, string obstacle, int entry = 0x06000001,
        bool hasIndices = true)
    {
        var reader = new KeptCompilationReader(new Loader(wasKept ? new([1], hasIndices ? UnitFunctionIndices.Write(new Dictionary<string, int> { ["M"] = 3 }, 0) : [], [], hasFacts ? Facts : []) : null), new Fingerprinter(options),
            new KeptFunctionIndexReader(), new KeptPlanReader(), new Stores());

        Assert.False(reader.Read(new(EmissionFixtures.Options, null!, Prepared(entry), StageFixtures.Inputs), ValidationTestData.Methods(),
            ValidationTestData.Fields()).Holds(out _, out var found));

        Assert.Equal(obstacle, found);
    }

    // Another build may have kept its files since the inputs were read.
    [Fact]
    public void ACompileOfOtherInputsIsNotRead()
    {
        var reader = new KeptCompilationReader(new Loader(new([1], [], [], Facts) { Compile = Guid.NewGuid() }), new Fingerprinter("these options"), new KeptFunctionIndexReader(), new KeptPlanReader(), new Stores());

        Assert.False(reader.Read(new(EmissionFixtures.Options, null!, Prepared(0x06000001), StageFixtures.Inputs), ValidationTestData.Methods(),
            ValidationTestData.Fields()).Holds(out _, out var found));

        Assert.Equal("the inputs are not those of the compile that was kept", found);
    }

    [Fact]
    public void NeedsEveryInput()
    {
        var reader = new KeptCompilationReader(new Loader(null), new Fingerprinter(""), new KeptFunctionIndexReader(), new KeptPlanReader(), new Stores());
        var request = new EarlyCutoffRequest(EmissionFixtures.Options, null!, null!, StageFixtures.Inputs);

        Assert.Throws<ArgumentNullException>(() => reader.Read(null!, ValidationTestData.Methods(), ValidationTestData.Fields()));
        Assert.Throws<ArgumentNullException>(() => reader.Read(request, null!, ValidationTestData.Fields()));
        Assert.Throws<ArgumentNullException>(() => reader.Read(request, ValidationTestData.Methods(), null!));
    }

    // A program whose entry point has the token, or none at 0.
    private static CompilationPreparation Prepared(int entry)
    {
        var assembly = new AssemblyIdentity("App");
        return new(ComponentBoundaryContract.Empty, new(entry == 0 ? null : new MethodDefinitionModel(new(assembly, entry),
            new(assembly, 0x02000001), "Main", true, MethodSignatureModel.Create(CliValueKind.Void), 0), []), [], ReachabilityRoots.Empty, null, null,
            StageFixtures.Prepared.OptimizationSettings, PlatformWorldCapabilities.Of(false, false, false));
    }

    // What was kept is refused before anything of the unit store is read.
    private sealed class Stores : IKeptUnitStoreOpener
    {
        public UnitStore Open(string directory, Guid compile) => throw new InvalidOperationException("The unit store was read.");
    }

    private sealed class Loader(UnitKeptCompile? kept) : IUnitKeptCompileLoader
    {
        public UnitKeptCompile? Load(string location)
        {
            Assert.Equal(StageFixtures.Inputs.Directory, location);
            return kept;
        }
    }

    private sealed class Fingerprinter(string fingerprint) : ICompilationOptionsFingerprinter
    {
        public string Fingerprint(CompilerOptions options)
        {
            Assert.Same(EmissionFixtures.Options, options);
            return fingerprint;
        }
    }
}
