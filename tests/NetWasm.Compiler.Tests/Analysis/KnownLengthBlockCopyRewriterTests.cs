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

public sealed class KnownLengthBlockCopyRewriterTests
{
    [Theory]
    [InlineData(2, "u2")]
    [InlineData(4, "i4")]
    [InlineData(8, "i8")]
    public void ABlockOfOneValuesSizeIsReadAndWrittenOnce(int length, string type)
    {
        foreach (var prefixes in new CilOperation[][] { [], [CilOperation.Unaligned] })
        {
            var rewritten = Rewrite(Copy(length, prefixes));

            Assert.Equal(["LoadArgument", "LoadArgument", "LoadInt32", "Pop", "Unaligned", "LoadObject " + type, "Unaligned",
                "StoreObject " + type, "Return"], Lines(rewritten));
            var stacks = ValidatedStacks.Create().Validate(new ControlFlowGraphBuilderFactory().Create().Build(rewritten)).InstructionEntryStacks;
            Assert.True(stacks.Values.Max(static stack => stack.Length) <= rewritten.MaxStack);
            Assert.Empty(stacks[rewritten.Instructions[^1].Offset]);
        }
    }

    // No other length is one value's, and a volatile copy stays the access the program asked for.
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(3)]
    [InlineData(6)]
    [InlineData(16)]
    [InlineData(4, CilOperation.Volatile)]
    public void AnotherLengthAndAVolatileCopyStay(int length, params CilOperation[] prefixes)
    {
        var body = Copy(length, prefixes);
        Assert.Same(body, Rewrite(body));
    }

    [Fact]
    public void ALengthTheBodyDoesNotFixStays()
    {
        var body = Body(new CilBuilder().Local(CilOperation.LoadArgument, 0).Local(CilOperation.LoadArgument, 1)
            .Local(CilOperation.LoadArgument, 2).Op(CilOperation.CopyBlock).Return());
        Assert.Same(body, Rewrite(body));
    }

    [Fact]
    public void ABodyWithoutACopyIsNotAnalyzed()
    {
        var body = Body(new CilBuilder().Return());
        Assert.Same(body, Rewrite(body));
    }

    [Fact]
    public void EveryArgumentIsRequired()
    {
        var (graphs, lengths, splicer) = (new ControlFlowGraphBuilderFactory().Create(), Lengths(), new ReplacedInstructionSplicer());
        Assert.Throws<ArgumentNullException>(() => new KnownLengthBlockCopyRewriter(null!, lengths, splicer));
        Assert.Throws<ArgumentNullException>(() => new KnownLengthBlockCopyRewriter(graphs, null!, splicer));
        Assert.Throws<ArgumentNullException>(() => new KnownLengthBlockCopyRewriter(graphs, lengths, null!));
        Assert.Throws<ArgumentNullException>(() => Rewrite(null!));
    }

    private static CilMethodBody Rewrite(CilMethodBody body) =>
        new KnownLengthBlockCopyRewriter(new ControlFlowGraphBuilderFactory().Create(), Lengths(), new ReplacedInstructionSplicer()).Rewrite(body);

    private static IKnownLengthAnalyzer Lengths() => KnownLengthAnalyzerFactory.Create(ValidatedStacks.Create(), new NoCalls());

    private static CilMethodBody Copy(int length, CilOperation[] prefixes)
    {
        var code = new CilBuilder().Local(CilOperation.LoadArgument, 0).Local(CilOperation.LoadArgument, 1).Op(CilOperation.LoadInt32, length);
        foreach (var prefix in prefixes) code = prefix == CilOperation.Unaligned ? code.Local(prefix, 1) : code.Op(prefix);
        return Body(code.Op(CilOperation.CopyBlock).Return());
    }

    private static CilMethodBody Body(CilBuilder code)
    {
        var assembly = new AssemblyIdentity("fixture");
        var method = new MethodDefinitionModel(new(assembly, 0x06000001), new(assembly, 0x02000001), "Run", true,
            MethodSignatureModel.Create(CliValueKind.Void, CliValueKind.ManagedAddress, CliValueKind.ManagedAddress, CliValueKind.I4), 1);
        return new(method, 3, [], code.Build());
    }

    private static string[] Lines(CilMethodBody body) => [.. body.Instructions.Select(static line =>
        line.Operand is CilOperand.TypeIdentity type ? $"{line.Operation} {type.Value.CanonicalName.Split(':')[^1]}" : line.Operation.ToString())];

    private sealed class NoCalls : ICalledMethodResolver
    {
        public MethodInstanceModel? Resolve(CilInstruction instruction) => null;
    }
}
