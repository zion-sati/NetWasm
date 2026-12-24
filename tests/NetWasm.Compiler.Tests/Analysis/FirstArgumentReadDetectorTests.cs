// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis;

using static KnownArguments.KnownArgumentTestKit;

public sealed class FirstArgumentReadDetectorTests
{
    private static readonly MethodInstanceModel Callee = Method("Callee", 50, 2);

    [Theory]
    [InlineData(CilOperation.LoadArgument, 0, true)]
    [InlineData(CilOperation.LoadArgumentAddress, 0, true)]
    [InlineData(CilOperation.StoreArgument, 0, true)]
    [InlineData(CilOperation.LoadArgument, 1, false)]
    [InlineData(CilOperation.LoadLocal, 0, false)]
    public void AMethodReadsTheArgumentAnInstructionNames(CilOperation operation, int index, bool reads) =>
        Assert.Equal(reads, new FirstArgumentReadDetector(new Bodies(Body(Callee, Row(operation, 0, new CilOperand.Index(index))))).Reads(Callee));

    [Fact]
    public void AMethodWithoutABodyMayReadIt() => Assert.True(new FirstArgumentReadDetector(new Bodies()).Reads(Callee));

    [Fact]
    public void TheBodiesAndTheMethodAreRequired()
    {
        Assert.Throws<ArgumentNullException>(() => new FirstArgumentReadDetector(null!));
        Assert.Throws<ArgumentNullException>(() => new FirstArgumentReadDetector(new Bodies()).Reads(null!));
    }
}
