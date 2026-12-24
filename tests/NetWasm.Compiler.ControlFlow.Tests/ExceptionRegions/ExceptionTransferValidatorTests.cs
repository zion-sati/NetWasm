// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow.ExceptionRegions;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.ControlFlow.Tests.ControlFlowTestSupport;

namespace NetWasm.Compiler.ControlFlow.Tests.ExceptionRegions;

public sealed class ExceptionTransferValidatorTests
{
    private static CilMethodBody Method(CilOperation operation, int? target = null, bool suspends = false) =>
        Body(CliValueKind.Void, 1, [],
            I(0, operation, target is { } to ? new CilOperand.BranchTarget(to) : null) with { Suspends = suspends },
            I(1, CilOperation.Nop));

    private static void Rejects(CilMethodBody body, FakeZoneIndex zones, string message) =>
        AssertDiagnostic(() => new ExceptionTransferValidator().Validate(body, zones), message);

    [Fact]
    public void AcceptsWhatTheZonesAllow()
    {
        var validator = new ExceptionTransferValidator();

        validator.Validate(Method(CilOperation.EndFilter), new FakeZoneIndex { Filter = static _ => true });
        validator.Validate(Method(CilOperation.EndFinally), new FakeZoneIndex { Cleanup = static _ => true });
        validator.Validate(Method(CilOperation.Rethrow), new FakeZoneIndex { Catch = static _ => true });
        validator.Validate(Method(CilOperation.Return), new FakeZoneIndex());
        validator.Validate(Method(CilOperation.Return, suspends: true),
            new FakeZoneIndex { Any = static _ => true, Tries = static _ => true });
        validator.Validate(Method(CilOperation.Branch, 1), new FakeZoneIndex());
        validator.Validate(Method(CilOperation.Leave, 1), new FakeZoneIndex { SameZones = static (_, _) => false });
    }

    [Theory]
    [InlineData(CilOperation.EndFilter, "endfilter appears outside an exception filter")]
    [InlineData(CilOperation.EndFinally, "endfinally appears outside a finally or fault handler")]
    [InlineData(CilOperation.Rethrow, "rethrow appears outside a catch handler")]
    public void RejectsATerminatorOutsideItsZone(CilOperation operation, string message) =>
        Rejects(Method(operation), new FakeZoneIndex(), message);

    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public void RejectsAReturnOutOfAProtectedRegion(bool suspends, bool onlyTries) =>
        Rejects(Method(CilOperation.Return, suspends: suspends),
            new FakeZoneIndex { Any = static _ => true, Tries = _ => onlyTries }, "return exits a protected exception region");

    [Fact]
    public void RejectsBranchesAndLeavesAcrossZones()
    {
        Rejects(Method(CilOperation.Branch, 1),
            new FakeZoneIndex { SameZones = static (_, _) => false, Filter = static offset => offset == 1 },
            "branch enters an exception filter");
        Rejects(Method(CilOperation.Branch, 1), new FakeZoneIndex { SameZones = static (_, _) => false },
            "branch crosses an exception-region boundary without leave");
        Rejects(Method(CilOperation.Leave, 1), new FakeZoneIndex { Leaves = static (_, _) => true },
            "leave originates in a filter, finally, or fault region");
        Rejects(Method(CilOperation.Leave, 1), new FakeZoneIndex { Entering = static (_, _) => true },
            "leave target does not exit to an enclosing exception region");
    }
}
