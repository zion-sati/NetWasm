// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests;

// The recall reads the memo its classifier shares: a remembered pair's relationship as it was classified, in that
// order of the pair; a pair the memo lacks is not recalled.
public sealed class RememberedTypeRelationshipsTests
{
    private static readonly CliTypeIdentity Int32 = CliTypeIdentity.Primitive("i4", CliValueKind.I4);
    private static readonly CliTypeIdentity Int64 = CliTypeIdentity.Primitive("i8", CliValueKind.I8);

    [Fact]
    public void RememberedPairIsRecalledAsClassified()
    {
        var memo = new TypePairMemo();
        const TypeRelationshipCharacteristics classified =
            TypeRelationshipCharacteristics.Hierarchy | TypeRelationshipCharacteristics.GenericVariance;
        memo.Add(Int32, Int64, (byte)classified);
        var recall = new RememberedTypeRelationships(memo);

        Assert.True(recall.TryRecall(Int32, Int64, out var relationship));
        Assert.Equal(classified, relationship.Characteristics);
        Assert.False(recall.TryRecall(Int64, Int32, out var reversed));
        Assert.Equal(default, reversed);
    }

    [Fact]
    public void NullMemoThrows() =>
        Assert.Throws<ArgumentNullException>(() => new RememberedTypeRelationships(null!));
}
