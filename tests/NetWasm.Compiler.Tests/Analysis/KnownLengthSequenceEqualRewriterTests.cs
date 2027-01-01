// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Tests.Analysis.Fusion;
using Xunit;

namespace NetWasm.Compiler.Tests.Analysis;

public sealed class KnownLengthSequenceEqualRewriterTests
{
    private static readonly CliTypeIdentity Reference = CliTypeIdentity.ManagedByReference(CliTypeIdentity.Primitive("u1", CliValueKind.I4));

    // Every byte is read, and none past the end, from both blocks alike.
    [Fact]
    public void TheReadsCoverTheLength()
    {
        for (var length = 1; length <= KnownLengthSequenceEqualRewriter.MaximumLength; length++)
        {
            var reads = Reads(Rewrite(Body(), (4, length)));
            Assert.Equal(reads.Where(static read => read.Block == 0).Select(static read => (read.Offset, read.Size)),
                reads.Where(static read => read.Block == 1).Select(static read => (read.Offset, read.Size)));
            Assert.Equal(Enumerable.Range(0, length), reads.SelectMany(static read => Enumerable.Range(read.Offset, read.Size)).Distinct().Order());
        }
    }

    [Theory]
    [InlineData(1, "LoadObject u1")]
    [InlineData(2, "Unaligned", "LoadObject u2")]
    [InlineData(4, "Unaligned", "LoadObject i4")]
    [InlineData(8, "Unaligned", "LoadObject i8")]
    public void ALengthOfOneReadIsOneComparison(int length, params string[] read) =>
        Assert.Equal(["LoadArgument 0", "LoadArgument 1", "LoadInt32", "ConvertNativeUInt", "Pop", "StoreLocal 1", "StoreLocal 0",
            "LoadLocal 0", .. read, "LoadLocal 1", .. read, "CompareEqual", "Pop", "Return"], Lines(Rewrite(Body(), (4, length))));

    [Fact]
    public void DifferencesOfSeveralReadsAreOred() =>
        Assert.Equal(["LoadLocal 0", "Unaligned", "LoadObject i8", "LoadLocal 1", "Unaligned", "LoadObject i8", "BitwiseXor",
            "LoadLocal 0", "LoadInt32", "ConvertNativeInt", "Add", "Unaligned", "LoadObject i8",
            "LoadLocal 1", "LoadInt32", "ConvertNativeInt", "Add", "Unaligned", "LoadObject i8", "BitwiseXor", "BitwiseOr",
            "LoadInt32", "ConvertInt64", "CompareEqual", "Pop", "Return"], Lines(Rewrite(Body(), (4, 12)))[7..]);

    [Fact]
    public void NothingIsEqualToNothing() =>
        Assert.Equal(["Pop", "StoreLocal 1", "StoreLocal 0", "LoadInt32", "LoadInt32", "CompareEqual", "Pop", "Return"], Lines(Rewrite(Body(), (4, 0)))[4..]);

    [Theory]
    [InlineData(-1)]
    [InlineData(KnownLengthSequenceEqualRewriter.MaximumLength + 1)]
    public void AnotherLengthStaysACall(int length)
    {
        var body = Body();
        Assert.Same(body, Rewrite(body, (4, length)));
    }

    [Fact]
    public void ABodyWithoutSuchCallsAndADisabledRuleKeepTheBody()
    {
        var body = Body();
        Assert.Same(body, Rewrite(body));
        Assert.Same(body, new KnownLengthSequenceEqualRewriter(new Calls((4, 8)), new ReplacedInstructionSplicer(), false).Rewrite(body));
    }

    // The stack never gets deeper than the body says, with values waiting below the call.
    [Theory]
    [InlineData(3)]
    [InlineData(7)]
    [InlineData(32)]
    public void TheStackIsAsDeepAsStated(int length)
    {
        var rewritten = Rewrite(Body(), (4, length));
        var stacks = ValidatedStacks.Create().Validate(new ControlFlowGraphBuilderFactory().Create().Build(rewritten)).InstructionEntryStacks;
        Assert.True(stacks.Values.Max(static stack => stack.Length) <= rewritten.MaxStack);
        Assert.Equal([Reference, Reference], rewritten.LocalSignatureTypes);
    }

    [Fact]
    public void EveryArgumentIsRequired()
    {
        Assert.Throws<ArgumentNullException>(() => new KnownLengthSequenceEqualRewriter(null!, new ReplacedInstructionSplicer(), true));
        Assert.Throws<ArgumentNullException>(() => new KnownLengthSequenceEqualRewriter(new Calls(), null!, true));
        Assert.Throws<ArgumentNullException>(() => Rewrite(null!));
    }

    private static CilMethodBody Rewrite(CilMethodBody body, params (int, long)[] calls) =>
        new KnownLengthSequenceEqualRewriter(new Calls(calls), new ReplacedInstructionSplicer(), true).Rewrite(body);

    // The arguments, a length and the call at index 4, which any instruction stands for.
    private static CilMethodBody Body()
    {
        var assembly = new AssemblyIdentity("fixture");
        var method = new MethodDefinitionModel(new(assembly, 0x06000001), new(assembly, 0x02000001), "Run", true,
            new(CliTypeIdentity.Primitive("void", CliValueKind.Void), [Reference, Reference]), 1);
        return new(method, 3, [], new CilBuilder().Local(CilOperation.LoadArgument, 0).Local(CilOperation.LoadArgument, 1)
            .Op(CilOperation.LoadInt32, 0).Op(CilOperation.ConvertNativeUInt).Op(CilOperation.Nop).Op(CilOperation.Pop).Return().Build());
    }

    private static string[] Lines(CilMethodBody body) => [.. body.Instructions.Select(static line => line.Operand switch
    {
        CilOperand.Index index when line.Operation != CilOperation.Unaligned => $"{line.Operation} {index.Value}",
        CilOperand.TypeIdentity type => $"{line.Operation} {type.Value.CanonicalName.Split(':')[^1]}",
        _ => line.Operation.ToString(),
    })];

    private static List<(int Block, int Offset, int Size)> Reads(CilMethodBody body)
    {
        var reads = new List<(int, int, int)>();
        var (block, offset) = (0, 0);
        foreach (var line in body.Instructions)
        {
            if (line is { Operation: CilOperation.LoadLocal, Operand: CilOperand.Index { Value: var local } }) (block, offset) = (local, 0);
            else if (line is { Operation: CilOperation.LoadInt32, Operand: CilOperand.ConstantI4 { Value: var value } }) offset = value;
            else if (line is { Operation: CilOperation.LoadObject, Operand: CilOperand.TypeIdentity { Value: var type } })
                reads.Add((block, offset, type.CanonicalName.Split(':')[^1][1] - '0'));
        }
        return reads;
    }

    private sealed class Calls(params (int, long)[] calls) : IKnownLengthCallFinder
    {
        public ImmutableArray<(int Call, long Length)> Find(CilMethodBody body, string name) => name == "SequenceEqual" ? [.. calls] : [];
    }
}
