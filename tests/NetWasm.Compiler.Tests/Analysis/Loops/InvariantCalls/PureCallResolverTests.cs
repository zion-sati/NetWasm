// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Loops;
using NetWasm.Compiler.Analysis.Loops.InvariantCalls;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.Loops.InvariantCalls.InvariantCallFixtures;

namespace NetWasm.Compiler.Tests.Analysis.Loops.InvariantCalls;

public sealed class PureCallResolverTests
{
    private static MethodInstanceModel? Resolve(CilInstruction instruction, params MethodInstanceModel[] pure) =>
        new PureCallResolver(new OperandCalledMethods(), new PureMethods(pure)).Resolve(instruction);

    [Fact]
    public void ACallOfAPureFunctionResolvesToIt() =>
        Assert.Same(Sqrt, Resolve(Call(Sqrt), Sqrt));

    [Fact]
    public void ACallOfAnotherFunctionResolvesToNothing() =>
        Assert.Null(Resolve(Call(Pow), Sqrt));

    [Fact]
    public void AnInstructionThatIsNoCallResolvesToNothingWithoutAskingWhatItCalls()
    {
        var calledMethods = new OperandCalledMethods();

        Assert.Null(new PureCallResolver(calledMethods, new PureMethods(Sqrt)).Resolve(Arg(0)));
        Assert.Equal(0, calledMethods.Asked);
    }

    [Fact]
    public void ACallOfNoKnownMethodResolvesToNothing() =>
        Assert.Null(Resolve(I(CilOperation.Call), Sqrt));

    [Fact]
    public void RejectsMissingCollaborators()
    {
        Assert.Throws<ArgumentNullException>(() => new PureCallResolver(null!, new PureMethods()));
        Assert.Throws<ArgumentNullException>(() => new PureCallResolver(new OperandCalledMethods(), null!));
    }
}
