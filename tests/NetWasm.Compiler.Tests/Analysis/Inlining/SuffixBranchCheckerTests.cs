// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.Inlining;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Inlining;

using static TerminalContinuationShapes;

public sealed class SuffixBranchCheckerTests
{
    private readonly ISuffixBranchChecker _checker =
        Assert.IsAssignableFrom<ISuffixBranchChecker>(new SuffixBranchChecker());

    [Theory]
    [InlineData(2, true)]
    [InlineData(3, true)]
    [InlineData(1, false)]
    public void AnInstructionThatBranchesToTheSuffixIsFound(int target, bool branchedInto)
    {
        var (request, suffix) = Request();
        var instructions = request.CallerBody.Instructions.SetItem(
            0, new(0, 1, CilOperation.Branch, new CilOperand.BranchTarget(target)));

        Assert.Equal(branchedInto, _checker.IsBranchedInto(
            request.CallerBody with { Instructions = instructions }, suffix));
    }

    [Fact]
    public void ABodyWithoutBranchesIsNotBranchedInto()
    {
        var (request, suffix) = Request();

        Assert.False(_checker.IsBranchedInto(request.CallerBody, suffix));
    }

    [Fact]
    public void RequiresABody()
    {
        Assert.Throws<ArgumentNullException>(() => _checker.IsBranchedInto(null!, []));
    }
}
