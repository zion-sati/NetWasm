// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Pipeline;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;
using NetWasm.Compiler.Tests.Pipeline.ModuleEmission;
using NetWasm.Compiler.Tests.Pipeline.Stages;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs;

public sealed class KeptCompilationReaderTests
{
    private static readonly byte[] Facts = KeptCompilationFacts.Write(new("these options", 96, StageFixtures.Manifest, [], [], null, false, null, null));

    // Each thing the cutoff needs of the last compile, missing or different in turn, says so.
    [Theory]
    [InlineData(false, true, "these options", "no compile was kept")]
    [InlineData(true, false, "these options", "the last compile kept no facts")]
    [InlineData(true, true, "others", "the last compile ran with other options")]
    [InlineData(true, true, "these options", "the last compile's plans cannot be replayed")]
    public void SaysWhatTheLastCompileLacks(bool wasKept, bool hasFacts, string options, string obstacle)
    {
        var reader = new KeptCompilationReader(new Loader(wasKept ? new([1], [2], [], hasFacts ? Facts : []) : null), new Fingerprinter(options));

        Assert.False(reader.Read(new(EmissionFixtures.Options, null!, null!, StageFixtures.Inputs), ValidationTestData.Methods(),
            ValidationTestData.Fields()).Holds(out _, out var found));

        Assert.Equal(obstacle, found);
    }

    [Fact]
    public void NeedsEveryInput()
    {
        var reader = new KeptCompilationReader(new Loader(null), new Fingerprinter(""));
        var request = new EarlyCutoffRequest(EmissionFixtures.Options, null!, null!, StageFixtures.Inputs);

        Assert.Throws<ArgumentNullException>(() => reader.Read(null!, ValidationTestData.Methods(), ValidationTestData.Fields()));
        Assert.Throws<ArgumentNullException>(() => reader.Read(request, null!, ValidationTestData.Fields()));
        Assert.Throws<ArgumentNullException>(() => reader.Read(request, ValidationTestData.Methods(), null!));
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
