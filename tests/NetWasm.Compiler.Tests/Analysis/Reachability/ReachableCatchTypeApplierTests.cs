// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Reachability;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Tests.Analysis.Reachability.Expansion;

namespace NetWasm.Compiler.Tests.Analysis.Reachability;

public sealed class ReachableCatchTypeApplierTests
{
    private readonly ExpansionSession _closure = new();
    private readonly ReachableCatchTypeApplier _applier = new();

    // Testing a catch reads its type's identity, so a constructed one keeps its own.
    [Fact]
    public void EachCatchesTypeIsARunTimeTypeTheCatchOnlyNames()
    {
        var (failure, failureType) = _closure.World.Define("Test.Failure");
        var (box, boxType) = _closure.World.Define("Test.Box", 1);
        var constructed = CliTypeIdentity.GenericInstantiation(boxType, [failureType]);
        _closure.World.Alias(constructed, box);

        _applier.Apply(_closure.Session, [Region(failureType), Region(null), Region(constructed)]);

        Assert.Equal([failureType, constructed], _closure.Ledger.RuntimeTypes);
        Assert.Empty(_closure.Ledger.TypeObjects);
        Assert.Equal([failure, box], _closure.Ledger.Types);
        Assert.Equal([constructed], _closure.Ledger.ConstructedTypes);
        Assert.Empty(_closure.Ledger.AllocatedTypes);
    }

    [Fact]
    public void AnOpenCatchTypeIsRejected()
    {
        var failure = Assert.Throws<CompilerException>(() =>
            _applier.Apply(_closure.Session, [Region(CliTypeIdentity.GenericParameter(method: false, 0))]));
        Assert.Equal(DiagnosticCode.UnsupportedMetadata, failure.Diagnostic.Code);
    }

    [Fact]
    public void RejectsAMissingSession() => Assert.Throws<ArgumentNullException>(() => _applier.Apply(null!, []));

    private static CilExceptionRegion Region(CliTypeIdentity? type) =>
        new(type is null ? CilExceptionRegionKind.Finally : CilExceptionRegionKind.Catch, 0, 1, 1, 1, null, null) { CatchTypeIdentity = type };
}
