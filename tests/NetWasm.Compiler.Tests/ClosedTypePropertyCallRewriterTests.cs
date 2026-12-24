// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests;

using static ClosedTypeShapes;

public sealed class ClosedTypePropertyCallRewriterTests
{
    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public void FoldsTheTokenMaterializationAndCallIntoTheAnswer(bool answer, int expected)
    {
        var type = Type(isValueType: true);
        var body = Body(type);
        var properties = new Properties("get_IsEnum");
        var answers = new Answers(answer);

        var rewritten = Rewriter(properties, answers).Rewrite(body);

        Assert.NotSame(body, rewritten);
        Assert.Equal(CilOperation.Nop, rewritten.Instructions[0].Operation);
        Assert.IsType<CilOperand.None>(rewritten.Instructions[0].Operand);
        Assert.Equal(CilOperation.Nop, rewritten.Instructions[1].Operation);
        Assert.IsType<CilOperand.None>(rewritten.Instructions[1].Operand);
        Assert.Equal(CilOperation.LoadInt32, rewritten.Instructions[2].Operation);
        Assert.Equal(expected, Assert.IsType<CilOperand.ConstantI4>(rewritten.Instructions[2].Operand).Value);
        Assert.Equal(body.Instructions[2], Assert.Single(properties.Calls));
        Assert.Equal(("get_IsEnum", type), Assert.Single(answers.Calls));
    }

    [Fact]
    public void FoldsVirtualGetterCall()
    {
        var body = Body(Type(isValueType: true), callOperation: CilOperation.CallVirtual);

        var rewritten = Rewriter(new Properties("get_IsValueType"), new Answers(true)).Rewrite(body);

        Assert.Equal(CilOperation.LoadInt32, rewritten.Instructions[2].Operation);
    }

    [Fact]
    public void LeavesACallTheReaderDoesNotRecognizeUnchanged()
    {
        var body = Body(Type(isValueType: true));
        var answers = new Answers(true);

        Assert.Same(body, Rewriter(new Properties(null), answers).Rewrite(body));
        Assert.Empty(answers.Calls);
    }

    [Fact]
    public void RejectsNullBody()
    {
        Assert.Throws<ArgumentNullException>(() => Rewriter(new Properties("get_IsEnum"), new Answers(true)).Rewrite(null!));
    }

    [Fact]
    public void LeavesShortBodyUnchanged()
    {
        var body = new CilMethodBody(Caller, 0, [], []);

        Assert.Same(body, Rewriter(new Properties("get_IsEnum"), new Answers(true)).Rewrite(body));
    }

    [Fact]
    public void LeavesOpenTypeUnchangedAndAsksNothing()
    {
        var body = Body(CliTypeIdentity.GenericParameter(method: false, 0));
        var properties = new Properties("get_IsEnum");

        Assert.Same(body, Rewriter(properties, new Answers(true)).Rewrite(body));
        Assert.Empty(properties.Calls);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    public void LeavesMalformedInstructionSequenceUnchanged(int malformedPart)
    {
        var instructions = Body(Type(isValueType: true)).Instructions.ToArray();
        instructions[0] = malformedPart switch
        {
            0 => instructions[0] with { Operation = CilOperation.Nop },
            1 => instructions[0] with { Operand = new CilOperand.None() },
            4 => instructions[0] with { NextOffset = 99 },
            _ => instructions[0],
        };
        instructions[1] = malformedPart switch
        {
            2 => instructions[1] with { Operation = CilOperation.Nop },
            5 => instructions[1] with { NextOffset = 99 },
            _ => instructions[1],
        };
        instructions[2] = malformedPart == 3
            ? instructions[2] with { Operation = CilOperation.Nop }
            : instructions[2];
        var body = Body([.. instructions]);

        Assert.Same(body, Rewriter(new Properties("get_IsEnum"), new Answers(true)).Rewrite(body));
    }

    // Control that enters at the materialization or at the call cannot be folded away.
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void LeavesAnEntryIntoTheSequenceUnchanged(int entry)
    {
        var body = Body(Type(isValueType: true));
        var properties = new Properties("get_IsEnum");

        Assert.Same(body, new ClosedTypePropertyCallRewriter(properties, new Answers(true), new Entries(entry)).Rewrite(body));
        Assert.Empty(properties.Calls);
    }

    [Fact]
    public void RejectsMissingDependencies()
    {
        var properties = new Properties(null);
        var answers = new Answers(true);

        Assert.Throws<ArgumentNullException>(() => new ClosedTypePropertyCallRewriter(null!, answers, new Entries()));
        Assert.Throws<ArgumentNullException>(() => new ClosedTypePropertyCallRewriter(properties, null!, new Entries()));
        Assert.Throws<ArgumentNullException>(() => new ClosedTypePropertyCallRewriter(properties, answers, null!));
    }

    // The rewriter composed of its real actors.
    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public void ComposedOfItsActorsFoldsAClosedTypeFact(bool isValueType, int expected)
    {
        var rewritten = Composed().Rewrite(Body(Type(isValueType)));

        Assert.Equal(CilOperation.LoadInt32, rewritten.Instructions[2].Operation);
        Assert.Equal(expected, Assert.IsType<CilOperand.ConstantI4>(rewritten.Instructions[2].Operand).Value);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ComposedOfItsActorsLeavesAnExceptionRegionEntryIntoTheSequenceUnchanged(bool filterEntry)
    {
        var region = new CilExceptionRegion(
            CilExceptionRegionKind.Catch,
            TryOffset: filterEntry ? 10 : 1,
            TryLength: 1,
            HandlerOffset: 20,
            HandlerLength: 1,
            CatchType: null,
            FilterOffset: filterEntry ? 1 : null);
        var body = Body(Type(isValueType: true)) with { ExceptionRegions = [region] };

        Assert.Same(body, Composed().Rewrite(body));
    }

    private static ClosedTypePropertyCallRewriter Composed() => new(
        new TypePropertyCallReader(new ClosedTypeFixedMethods(Getter()), new ClosedTypeSymbols()),
        new ClosedTypePropertyAnswerer(new ClosedTypeDefinitions()),
        new NonFallthroughEntryFinder());

    private static ClosedTypePropertyCallRewriter Rewriter(Properties properties, Answers answers) =>
        new(properties, answers, new Entries());

    private sealed class Properties(string? answer) : ITypePropertyCallReader
    {
        public List<CilInstruction> Calls { get; } = [];

        public string? Read(CilInstruction call)
        {
            Calls.Add(call);
            return answer;
        }
    }

    private sealed class Answers(bool answer) : IClosedTypePropertyAnswerer
    {
        public List<(string Property, CliTypeIdentity Type)> Calls { get; } = [];

        public bool Answer(string property, CliTypeIdentity type)
        {
            Calls.Add((property, type));
            return answer;
        }
    }

    private sealed class Entries(params int[] offsets) : INonFallthroughEntryFinder
    {
        public IReadOnlySet<int> Find(CilMethodBody body) => offsets.ToHashSet();
    }
}
