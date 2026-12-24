// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Arrays;
using NetWasm.Compiler.Analysis.NullChecks;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.Loops.LoopLayouts;

namespace NetWasm.Compiler.Tests.Analysis.Arrays;

// The writer's body is kept, its bounds proved again, when each data reference before a loop is proven.
public sealed class ArrayAddressInductionRewriterTests
{
    private static readonly CilMethodBody Original = Body([], Op(CilOperation.Nop), Op(CilOperation.Return));
    private static readonly CilMethodBody Written = Body([], Op(CilOperation.Nop), Op(CilOperation.Nop), Op(CilOperation.Return));
    private static readonly CilMethodBody Proved = Body([], Op(CilOperation.Return));

    public static TheoryData<string, bool> Cases() => new()
    {
        { "nothing written", false },
        { "nothing unproven", true },
        { "every unproven reference proven", true },
        { "one unproven reference not proven", false },
        { "disabled", false },
    };

    [Theory]
    [MemberData(nameof(Cases))]
    public void KeepsTheRewriteOnlyWhenEveryDataReferenceIsProven(string shape, bool kept)
    {
        ArrayAddressInduction? induction = shape switch
        {
            "nothing written" => null,
            "nothing unproven" => new(Written, []),
            "one unproven reference not proven" => new(Written, [3, 9]),
            _ => new(Written, [3, 5]),
        };
        var nonNull = new NonNull([3, 5, 8]);
        var bounds = new Bounds();

        var result = new ArrayAddressInductionRewriter(new Writer(induction), nonNull, bounds, shape != "disabled").Rewrite(Original);

        Assert.Same(kept ? Proved : Original, result);
        Assert.Equal(shape is "every unproven reference proven" or "one unproven reference not proven", nonNull.Asked);
    }

    [Fact]
    public void CollaboratorsAndBodyAreRequired()
    {
        var writer = new Writer(null);
        var nonNull = new NonNull([]);
        var bounds = new Bounds();

        Assert.Throws<ArgumentNullException>(() => new ArrayAddressInductionRewriter(null!, nonNull, bounds, true));
        Assert.Throws<ArgumentNullException>(() => new ArrayAddressInductionRewriter(writer, null!, bounds, true));
        Assert.Throws<ArgumentNullException>(() => new ArrayAddressInductionRewriter(writer, nonNull, null!, true));
        Assert.Throws<ArgumentNullException>(() => new ArrayAddressInductionRewriter(writer, nonNull, bounds, true).Rewrite(null!));
    }

    private sealed class Writer(ArrayAddressInduction? induction) : IArrayAddressInductionWriter
    {
        public ArrayAddressInduction? Write(CilMethodBody body) =>
            ReferenceEquals(body, Original) ? induction : throw new InvalidOperationException();
    }

    private sealed class NonNull(ImmutableHashSet<int> offsets) : INonNullReferenceFinder
    {
        public bool Asked { get; private set; }

        public ImmutableHashSet<int> Find(CilMethodBody body)
        {
            Asked = ReferenceEquals(body, Written) ? true : throw new InvalidOperationException();
            return offsets;
        }
    }

    private sealed class Bounds : IArrayBoundsCheckEliminator
    {
        public CilMethodBody Rewrite(CilMethodBody body) => ReferenceEquals(body, Written) ? Proved : throw new InvalidOperationException();
    }
}
