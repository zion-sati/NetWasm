// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Tests.Analysis.Allocations.ObjectReplacement;

namespace NetWasm.Compiler.Tests.Analysis;

using static ObjectReplacementFixtures;

public sealed class CilPrefixesTests
{
    private static readonly CilOperand Request = new CilOperand.MethodInstance(Method(9, "CallDirectVirtual", isStatic: true, Pair) with
    {
        DeclaringType = CliTypeIdentity.Named(Assembly, "System.Runtime.CompilerServices", "RuntimeAsync", false),
    });

    [Theory]
    [InlineData(CilOperation.Constrained)]
    [InlineData(CilOperation.Readonly)]
    [InlineData(CilOperation.Volatile)]
    [InlineData(CilOperation.Unaligned)]
    public void APrefixBelongsToTheInstructionAfterIt(CilOperation prefix)
    {
        var instructions = Code(CilOperation.LoadNull, prefix, prefix, CilOperation.CallVirtual);

        Assert.Equal(1, CilPrefixes.FirstOf(instructions, 3));
        Assert.Equal(0, CilPrefixes.FirstOf(instructions, 0));
        Assert.False(CilPrefixes.StandsAlone(instructions, 3));
        Assert.Equal(prefix == CilOperation.Constrained, CilPrefixes.IsConstrained(instructions, 3));
    }

    [Fact]
    public void ACallWithNothingOfItsOwnBeforeItStandsAlone()
    {
        var instructions = Code(CilOperation.CallVirtual, CilOperation.LoadNull, CilOperation.CallVirtual);

        Assert.All([0, 2], index => Assert.True(CilPrefixes.StandsAlone(instructions, index)));
        Assert.All([0, 2], index => Assert.False(CilPrefixes.IsConstrained(instructions, index)));
    }

    // The request is for the call right after it.
    [Fact]
    public void ACallThatWasRequestedDoesNotStandAlone()
    {
        var instructions = Body(new CilBuilder().Op(CilOperation.Call, Request).Op(CilOperation.CallVirtual).Op(CilOperation.CallVirtual)).Instructions;

        Assert.False(CilPrefixes.StandsAlone(instructions, 1));
        Assert.False(CilPrefixes.IsConstrained(instructions, 1));
        Assert.True(CilPrefixes.StandsAlone(instructions, 2));
    }

    private static ImmutableArray<CilInstruction> Code(params CilOperation[] operations)
    {
        var code = new CilBuilder();
        foreach (var operation in operations) code.Op(operation);
        return Body(code).Instructions;
    }
}
