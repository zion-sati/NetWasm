// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow.ExceptionRegions;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.ControlFlow.Tests.ControlFlowTestSupport;

namespace NetWasm.Compiler.ControlFlow.Tests.ExceptionRegions;

using static ZoneBodies;

public sealed class ExceptionClauseValidatorTests
{
    private static CilMethodBody Instructions(CilExceptionRegion region, params (int Offset, CilOperation Operation, int? Target)[] at)
    {
        var instructions = Enumerable.Range(0, 8).Select(offset =>
        {
            var given = at.Where(item => item.Offset == offset).ToArray();
            return given.Length == 0
                ? I(offset, CilOperation.Nop)
                : I(offset, given[0].Operation, given[0].Target is { } target ? new CilOperand.BranchTarget(target) : null);
        });
        return Body(CliValueKind.Void, 1, [], [.. instructions]) with { ExceptionRegions = [region] };
    }

    private static void Rejects(CilMethodBody body, string message) =>
        AssertDiagnostic(() => new ExceptionClauseValidator().Validate(body, 8), message);

    // try [0, 2), filter [2, 4) ending in endfilter, handler [4, 6).
    private static readonly CilExceptionRegion Filter = Region(CilExceptionRegionKind.Filter, 0, 2, 4, 2, 2);

    [Fact]
    public void AcceptsEachKindOfClause()
    {
        var validator = new ExceptionClauseValidator();

        validator.Validate(Instructions(Region(CilExceptionRegionKind.Catch, 0, 2, 2, 2)), 8);
        validator.Validate(Instructions(Region(CilExceptionRegionKind.Catch, 4, 2, 0, 2)), 8);
        validator.Validate(Instructions(Filter, (2, CilOperation.Branch, 3), (3, CilOperation.EndFilter, null)), 8);
        validator.Validate(Instructions(Region(CilExceptionRegionKind.Finally, 0, 2, 2, 2), (3, CilOperation.EndFinally, null)), 8);
        validator.Validate(Instructions(Region(CilExceptionRegionKind.Fault, 0, 2, 2, 6), (7, CilOperation.Throw, null)), 8);
        validator.Validate(Instructions(Region(CilExceptionRegionKind.Finally, 0, 2, 2, 2), (3, CilOperation.Branch, 2)), 8);
        validator.Validate(Instructions(Region(CilExceptionRegionKind.Finally, 0, 2, 2, 2), (3, CilOperation.Leave, 2)), 8);
        validator.Validate(Instructions(Region(CilExceptionRegionKind.Finally, 0, 2, 2, 2), (3, CilOperation.Rethrow, null)), 8);
    }

    [Theory]
    [InlineData(0, 0, 2, 2, "try range is invalid")]
    [InlineData(-1, 2, 2, 2, "try range is invalid")]
    [InlineData(0, 2, 2, 7, "handler range is invalid")]
    [InlineData(0, 2, 8, 0, "handler range is invalid")]
    [InlineData(0, 3, 2, 2, "try and handler ranges overlap")]
    public void RejectsBadRanges(int tryOffset, int tryLength, int handlerOffset, int handlerLength, string message) =>
        Rejects(Instructions(Region(CilExceptionRegionKind.Catch, tryOffset, tryLength, handlerOffset, handlerLength)), message);

    [Fact]
    public void RejectsRangesThatDoNotFallOnInstructions()
    {
        var body = Body(CliValueKind.Void, 1, [], I(0, CilOperation.Nop), I(2, CilOperation.Nop), I(9, CilOperation.Nop))
            with
        { ExceptionRegions = [Region(CilExceptionRegionKind.Catch, 1, 1, 2, 2)] };

        AssertDiagnostic(() => new ExceptionClauseValidator().Validate(body, 8), "try range is invalid");
        AssertDiagnostic(() => new ExceptionClauseValidator().Validate(body with
        {
            ExceptionRegions = [Region(CilExceptionRegionKind.Catch, 0, 1, 2, 2)],
        }, 8), "try range is invalid");
        AssertDiagnostic(() => new ExceptionClauseValidator().Validate(body, -1), "try range is invalid");
    }

    [Fact]
    public void RejectsACatchWithoutATypeOrWithAFilter()
    {
        var region = Region(CilExceptionRegionKind.Catch, 0, 2, 2, 2);

        Rejects(Instructions(region with { CatchType = null }), "catch clause has invalid token or filter offset");
        Rejects(Instructions(region with { FilterOffset = 2 }), "catch clause has invalid token or filter offset");
    }

    [Fact]
    public void RejectsAFilterWithATypeOrNoOffsetOrABadRange()
    {
        Rejects(Instructions(Filter with { CatchType = TypeKey }), "filter clause has invalid token or missing filter offset");
        Rejects(Instructions(Filter with { FilterOffset = null }), "filter clause has invalid token or missing filter offset");
        Rejects(Instructions(Filter with { FilterOffset = 20 }), "filter range is invalid");
        Rejects(Instructions(Filter with { FilterOffset = 4 }), "filter range is invalid");
        Rejects(Instructions(Filter with { FilterOffset = 1 }), "filter range is invalid");
        Rejects(Instructions(Filter), "filter must end with endfilter");
    }

    [Theory]
    [InlineData(CilOperation.Return)]
    [InlineData(CilOperation.Leave)]
    [InlineData(CilOperation.Rethrow)]
    [InlineData(CilOperation.EndFinally)]
    public void RejectsAControlTransferInAFilter(CilOperation operation) =>
        Rejects(Instructions(Filter, (2, operation, null), (3, CilOperation.EndFilter, null)),
            "filter contains a forbidden control transfer");

    [Theory]
    [InlineData(0)]
    [InlineData(4)]
    public void RejectsABranchOutOfAFilter(int target) =>
        Rejects(Instructions(Filter, (2, CilOperation.Branch, target), (3, CilOperation.EndFilter, null)),
            "branch exits an exception filter");

    [Fact]
    public void RejectsACleanupWithATypeOrAFilterOrWithoutItsTerminator()
    {
        var region = Region(CilExceptionRegionKind.Finally, 0, 2, 2, 2);

        Rejects(Instructions(region with { CatchType = TypeKey }), "finally clause has a catch token or filter offset");
        Rejects(Instructions(region with { FilterOffset = 2 }), "finally clause has a catch token or filter offset");
        Rejects(Instructions(region), "finally must end with endfinally");
        Rejects(Instructions(region with { Kind = CilExceptionRegionKind.Fault }), "fault must end with endfinally");
    }

    [Fact]
    public void RejectsAnUnknownKind() =>
        Rejects(Instructions(Region(CilExceptionRegionKind.Catch, 0, 2, 2, 2) with { Kind = (CilExceptionRegionKind)9 }),
            "unknown exception region kind");
}
