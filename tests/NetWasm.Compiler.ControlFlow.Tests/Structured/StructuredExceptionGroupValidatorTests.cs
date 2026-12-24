// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.Structured;
using static NetWasm.Compiler.ControlFlow.Tests.Structured.StructuredExceptionFixtures;

namespace NetWasm.Compiler.ControlFlow.Tests.Structured;

// A group's own facts, over a fake of the clause check.
public sealed class StructuredExceptionGroupValidatorTests
{
    private readonly Clauses _clauses = new();

    [Fact]
    public void RejectsMissingArguments()
    {
        var method = Method();
        var group = Group(method);

        Assert.Throws<ArgumentNullException>(() => new StructuredExceptionGroupValidator(null!));
        Assert.Throws<ArgumentNullException>(() => Validator().Validate(new(0), null!, method));
        Assert.Throws<ArgumentNullException>(() => Validator().Validate(new(0), group, null!));
    }

    [Fact]
    public void AConsistentGroupIsAcceptedAndEachOfItsClausesIsChecked()
    {
        var method = Method();
        var first = Catch(method);
        var second = Finally(method);
        var group = Group(method) with { Clauses = [first, second] };

        Validator().Validate(new(0), group, method);

        Assert.Equal([first, second], _clauses.Seen);
        Assert.All(_clauses.Methods, seen => Assert.Same(method, seen));
    }

    [Fact]
    public void AKeyThatIsNotTheGroupsIdentityIsRejected()
    {
        var method = Method();

        var failure = Assert.Throws<InvalidOperationException>(() => Validator().Validate(new(1), Group(method), method));

        Assert.Contains("key does not match its identity", failure.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(-1, 1)]
    [InlineData(0, 0)]
    public void AnInvalidProtectedRangeIsRejected(int offset, int length)
    {
        var method = Method();
        var group = Group(method) with { TryOffset = offset, TryLength = length };

        var failure = Assert.Throws<InvalidOperationException>(() => Validator().Validate(new(0), group, method));

        Assert.Contains("invalid protected source range", failure.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public void InconsistentProtectedBlocksAreRejected(int shape)
    {
        var method = Method();
        var block = Block(method);
        var group = shape switch
        {
            0 => Group(method) with { ProtectedBlocks = default },
            1 => Group(method) with { ProtectedBlocks = [] },
            2 => Group(method) with { ProtectedBlocks = [block.Id, block.Id] },
            3 => Group(method) with { ProtectedBlocks = [new(9)] },
            _ => Group(method) with { TryOffset = 1, TryLength = 4 },
        };

        var failure = Assert.Throws<InvalidOperationException>(() => Validator().Validate(new(0), group, method));

        Assert.Contains("inconsistent protected block facts", failure.Message, StringComparison.Ordinal);
    }

    // A block that starts at or past the end of the protected range is not protected by it.
    [Fact]
    public void ABlockStartingAtTheEndOfTheProtectedRangeIsRejected()
    {
        var method = Method();
        var moved = method with { Blocks = method.Blocks.SetItem(Block(method).Id, Block(method) with { StartOffset = 1 }) };

        var failure = Assert.Throws<InvalidOperationException>(() => Validator().Validate(new(0), Group(moved), moved));

        Assert.Contains("inconsistent protected block facts", failure.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void ADuplicateContinuationIdentityIsRejected()
    {
        var method = Method();
        var group = Group(method) with { NormalContinuations = [Continuation(method, 0), Continuation(method, 0)] };

        var failure = Assert.Throws<InvalidOperationException>(() => Validator().Validate(new(0), group, method));

        Assert.Contains("duplicate continuation identity", failure.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AContinuationWhoseTargetIsUnknownOrStartsElsewhereIsRejected(bool unknown)
    {
        var method = Method();
        var continuation = unknown
            ? Continuation(method, 0) with { Target = new(9) }
            : Continuation(method, 0) with { TargetOffset = 3 };
        var group = Group(method) with { NormalContinuations = [continuation] };

        var failure = Assert.Throws<InvalidOperationException>(() => Validator().Validate(new(0), group, method));

        Assert.Contains("continuation has an inconsistent target", failure.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void ADistinctConsistentContinuationListIsAccepted()
    {
        var method = Method();
        var group = Group(method) with { NormalContinuations = [Continuation(method, 0), Continuation(method, 1)] };

        Validator().Validate(new(0), group, method);
    }

    [Fact]
    public void AJoinBlockThatIsUnknownIsRejectedAndOneThatIsKnownIsAccepted()
    {
        var method = Method();

        Validator().Validate(new(0), Group(method) with { ContinuationJoinBlock = Block(method).Id }, method);
        var failure = Assert.Throws<InvalidOperationException>(() =>
            Validator().Validate(new(0), Group(method) with { ContinuationJoinBlock = new(9) }, method));

        Assert.Contains("join references an unknown block", failure.Message, StringComparison.Ordinal);
    }

    // The group's own facts are checked before its clauses.
    [Fact]
    public void NoClauseIsCheckedOnceAFactFails()
    {
        var method = Method();
        var group = Group(method) with { TryLength = 0, Clauses = [Catch(method)] };

        Assert.Throws<InvalidOperationException>(() => Validator().Validate(new(0), group, method));

        Assert.Empty(_clauses.Seen);
    }

    private StructuredExceptionGroupValidator Validator() => new(_clauses);

    private static StructuredExceptionContinuation Continuation(StructuredMethod method, int id) =>
        new(new(id), 0, Block(method).Id, StructuredSequence.Empty);

    private sealed class Clauses : IStructuredExceptionClauseValidator
    {
        public List<StructuredExceptionClause> Seen { get; } = [];

        public List<StructuredMethod> Methods { get; } = [];

        public void Validate(StructuredExceptionClause clause, StructuredMethod method)
        {
            Seen.Add(clause);
            Methods.Add(method);
        }
    }
}
