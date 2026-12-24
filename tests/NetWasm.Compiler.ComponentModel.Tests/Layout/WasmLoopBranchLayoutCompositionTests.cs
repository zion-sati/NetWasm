// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Globalization;
using NetWasm.Compiler.ComponentModel.Layout;
using NetWasm.Compiler.ComponentModel.Merging;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.ComponentModel.Tests.Layout.LoopLayoutModules;

namespace NetWasm.Compiler.ComponentModel.Tests.Layout;

// The loop branch layout over fakes of its four actors: what it asks each and in which order.
public sealed class WasmLoopBranchLayoutCompositionTests
{
    private static readonly byte[] NoLocals = [0x00];
    private static readonly (byte[], byte[])[] Types = [([I32], []), ([I32], [I32])];

    [Theory]
    [InlineData("sections")]
    [InlineData("signatures")]
    [InlineData("bodies")]
    [InlineData("rebuilder")]
    public void ConstructorRejectsMissingDependency(string dependency)
    {
        var log = new List<string>();

        var error = Assert.Throws<ArgumentNullException>(() => new WasmLoopBranchLayout(
            dependency == "sections" ? null! : new Fakes(log),
            dependency == "signatures" ? null! : new Fakes(log),
            dependency == "bodies" ? null! : new Fakes(log),
            dependency == "rebuilder" ? null! : new Fakes(log)));

        Assert.Equal(dependency, error.ParamName);
    }

    [Fact]
    public void ANullModuleIsRejectedBeforeAnyActorIsAsked()
    {
        var log = new List<string>();
        var fakes = new Fakes(log);

        Assert.Throws<ArgumentNullException>(() => new WasmLoopBranchLayout(fakes, fakes, fakes, fakes).LayOut(null!));
        Assert.Empty(log);
    }

    [Fact]
    public void ChecksTheSectionsReadsTheSignaturesLaysOutEachBodyAndRebuildsWithTheLaidOutOnes()
    {
        var log = new List<string>();
        var fakes = new Fakes(log, laidOut: [[1, 2, 3], null], counts: [new(Exits: 1), new(TrapExits: 2)]);
        var module = Module(Types, [new(0, NoLocals, Code(Op(Nop))), new(1, NoLocals, Code(Op(Nop)))],
            ("producers", [0x00]));

        var result = new WasmLoopBranchLayout(fakes, fakes, fakes, fakes).LayOut(module);

        Assert.Equal(["check 1", "read 2", "lay 0 type0", "lay 1 type1", "rebuild 2 [3,-]"], log);
        Assert.Equal(new WasmLoopBranchLayoutCounts(Exits: 1, TrapExits: 2), result.Counts);
        Assert.Equal(Fakes.Rebuilt, result.Module);
    }

    [Fact]
    public void ABodyNoneOfWhoseLoopsChangeLeavesTheModuleItWasGiven()
    {
        var log = new List<string>();
        var fakes = new Fakes(log, laidOut: [null, null], counts: [new(TrapExits: 1), default]);
        var module = Module(Types, [new(0, NoLocals, Code(Op(Nop))), new(1, NoLocals, Code(Op(Nop)))]);

        var result = new WasmLoopBranchLayout(fakes, fakes, fakes, fakes).LayOut(module);

        Assert.Same(module, result.Module);
        Assert.Equal(new WasmLoopBranchLayoutCounts(TrapExits: 1), result.Counts);
        Assert.DoesNotContain(log, entry => entry.StartsWith("rebuild", StringComparison.Ordinal));
    }

    [Fact]
    public void AFunctionNamingAnUndefinedTypeStopsTheLayoutBeforeAnyBodyIsLaidOut()
    {
        var log = new List<string>();
        var fakes = new Fakes(log);
        var module = Module(Types, [new(9, NoLocals, Code(Op(Nop)))]);

        var error = Assert.Throws<CompilerException>(() => new WasmLoopBranchLayout(fakes, fakes, fakes, fakes).LayOut(module));

        Assert.Contains("function 0 names type 9", error.Message, StringComparison.Ordinal);
        Assert.Equal(["check 0", "read 2"], log);
    }

    [Fact]
    public void AGuardThatRejectsTheModuleStopsTheLayoutBeforeAnySignatureIsRead()
    {
        var log = new List<string>();
        var fakes = new Fakes(log, rejectSections: true);
        var module = Module(Types, [new(0, NoLocals, Code(Op(Nop)))]);

        Assert.Throws<CompilerException>(() => new WasmLoopBranchLayout(fakes, fakes, fakes, fakes).LayOut(module));
        Assert.Equal(["check 0"], log);
    }

    private sealed class Fakes(
        List<string> log,
        byte[]?[]? laidOut = null,
        WasmLoopBranchLayoutCounts[]? counts = null,
        bool rejectSections = false) :
        IWasmOffsetSectionGuard, IWasmFunctionSignatureReader, IWasmLoopBodyLayout, IWasmCodeSectionRebuilder
    {
        public static readonly byte[] Rebuilt = [9, 9, 9];

        private int _bodies;

        public void Check(byte[] module, IReadOnlyList<WasmMergeRange> customSections)
        {
            log.Add($"check {customSections.Count}");
            if (rejectSections) throw new CompilerException(new CompilerDiagnostic(DiagnosticCode.RuntimeContract, "rejected"));
        }

        public WasmFunctionSignature[] Read(byte[] module, IReadOnlyList<WasmMergeRange> types)
        {
            log.Add($"read {types.Count}");
            return [.. types.Select(_ => new WasmFunctionSignature([], []))];
        }

        public WasmLoopBodyLayoutResult Lay(
            byte[] module,
            WasmMergeRange body,
            WasmFunctionSignature signature,
            IReadOnlyList<WasmFunctionSignature> types)
        {
            var index = _bodies++;
            log.Add($"lay {index} type{types.ToList().FindIndex(known => ReferenceEquals(known, signature))}");
            return new(laidOut?[index], counts?[index] ?? default);
        }

        public byte[] Rebuild(byte[] module, IReadOnlyList<WasmMergeRange> original, IReadOnlyList<byte[]?> bodies)
        {
            log.Add($"rebuild {original.Count} [{string.Join(',', bodies.Select(b => b is null ? "-" : b.Length.ToString(CultureInfo.InvariantCulture)))}]");
            return Rebuilt;
        }
    }
}
