// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Allocations;
using NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Allocations.ObjectReplacement;

using static ObjectReplacementFixtures;

// The replacer's own decisions, with its steps standing in.
public sealed class ObjectReplacementStepTests
{
    private static readonly CilMethodBody Allocating = Body(new CilBuilder().New(0).New(1).New(2).Return());
    private readonly Steps _steps = new();

    private CilMethodBody Rewrite(CilMethodBody body, bool enabled = true) =>
        new NonEscapingAllocationReplacer(new NonFallthroughEntryFinder(), _steps, _steps, _steps, _steps, enabled).Rewrite(body);

    [Fact]
    public void ABodyWithoutAllocationsOrWithTheRewriteOffIsLeft()
    {
        var plain = Body(new CilBuilder().Return());

        Assert.Same(plain, Rewrite(plain));
        Assert.Same(Allocating, Rewrite(Allocating, enabled: false));
        Assert.Equal(0, _steps.Searches);
        Assert.Throws<ArgumentNullException>(() => Rewrite(null!));
    }

    [Fact]
    public void ABodyWithNothingToReplaceIsLeftUnread()
    {
        Assert.Same(Allocating, Rewrite(Allocating));
        Assert.Equal((1, 0), (_steps.Searches, _steps.Reads));
    }

    // One plan a type, in the order the types are first allocated, of the ones that can be replaced.
    [Fact]
    public void EachTypesAllocationsArePlannedTogether()
    {
        _steps.Found = [Allocation(0, 0), Allocation(2, 1) with { Type = Other }, Allocation(4, 2)];

        Assert.Same(_steps.Result, Rewrite(Allocating));

        Assert.Equal(["0,4", "2"], _steps.Planned);
        Assert.Equal([0, 2], _steps.Written.Select(static replaced => replaced.Allocations[0].Index));

        _steps.Refused = Pair;
        Rewrite(Allocating);
        Assert.Equal(2, Assert.Single(_steps.Written).Allocations[0].Index);
    }

    [Fact]
    public void ABodyWhoseObjectsAllEscapeIsLeft()
    {
        _steps.Found = [Allocation(0, 0)];
        _steps.Refused = Pair;

        Assert.Same(Allocating, Rewrite(Allocating));
        Assert.Empty(_steps.Written);
    }

    private sealed class Steps : IReplaceableAllocationFinder, IObjectReplacementMethodReader, IReplaceableObjectPlanner, IObjectReplacementWriter
    {
        public IReadOnlyList<ReplaceableAllocation> Found { get; set; } = [];

        public CliTypeIdentity? Refused { get; set; }

        public int Searches { get; private set; }

        public int Reads { get; private set; }

        public List<string> Planned { get; } = [];

        public IReadOnlyList<ReplaceableObject> Written { get; private set; } = [];

        public CilMethodBody Result { get; } = Body(new CilBuilder().Return());

        public IReadOnlyList<ReplaceableAllocation> Find(CilMethodBody body, IReadOnlySet<int> entries)
        {
            Searches++;
            return Found;
        }

        public ObjectReplacementMethod Read(CilMethodBody body, IReadOnlySet<int> entries)
        {
            Reads++;
            return Facts(body);
        }

        public ReplaceableObject? Plan(ObjectReplacementMethod method, ImmutableArray<ReplaceableAllocation> allocations)
        {
            Planned.Add(string.Join(',', allocations.Select(static allocation => allocation.Index)));
            return allocations[0].Type == Refused ? null : new(allocations, [], ImmutableDictionary<EntityKey, CliTypeIdentity>.Empty);
        }

        public CilMethodBody Write(CilMethodBody body, IReadOnlyList<ReplaceableObject> objects)
        {
            Written = objects;
            return Result;
        }
    }
}
