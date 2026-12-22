// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow.ExceptionRegions;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.ControlFlow.Tests.ControlFlowTestSupport;

namespace NetWasm.Compiler.ControlFlow.Tests.ExceptionRegions;

public sealed class UnprotectedBodyValidatorTests
{
    [Theory]
    [InlineData(CilOperation.EndFilter, "endfilter appears outside an exception filter")]
    [InlineData(CilOperation.EndFinally, "endfinally appears outside a finally or fault handler")]
    [InlineData(CilOperation.Rethrow, "rethrow appears outside a catch handler")]
    public void RejectsWhatNeedsARegion(CilOperation operation, string message)
    {
        var body = Body(CliValueKind.Void, 1, [], I(0, CilOperation.Nop), I(1, operation));
        var validator = new UnprotectedBodyValidator();

        AssertDiagnostic(() => validator.Validate(body), message);
    }

    [Fact]
    public void AcceptsOtherInstructions() =>
        new UnprotectedBodyValidator().Validate(Body(CliValueKind.Void, 1, [], I(0, CilOperation.Nop), I(1, CilOperation.Return)));
}
