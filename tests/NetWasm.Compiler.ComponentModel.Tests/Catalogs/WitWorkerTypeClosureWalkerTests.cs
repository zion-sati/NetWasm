// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Text.Json;
using NetWasm.Compiler.ComponentModel.Catalogs;
using static NetWasm.Compiler.ComponentModel.Tests.Catalogs.WitWorkerFixtures;

namespace NetWasm.Compiler.ComponentModel.Tests.Catalogs;

// The types the roots reach, each once, in the order they are first met; a type of the closure that is not in the
// document, or that reaches itself, is rejected.
public sealed class WitWorkerTypeClosureWalkerTests
{
    // A type of kind {"c":[...]} has the listed types as its children.
    private readonly Children _references = new();
    private readonly Formats _types = new();
    private readonly WitWorkerTypeClosureWalker _walker;

    public WitWorkerTypeClosureWalkerTests() => _walker = new(_references, _types);

    [Fact]
    public void ConstructorRejectsMissingDependency()
    {
        Assert.Throws<ArgumentNullException>(() => new WitWorkerTypeClosureWalker(null!, _types));
        Assert.Throws<ArgumentNullException>(() => new WitWorkerTypeClosureWalker(_references, null!));
        Assert.Throws<ArgumentNullException>(() => _walker.Walk(null!, []));
    }

    [Fact]
    public void NoRootsReachNothing() =>
        Assert.Empty(_walker.Walk(Document([]), []));

    [Fact]
    public void APrimitiveRootIsFormattedAndIsNoType()
    {
        var primitive = new WitTypeReference.Primitive("u8");

        Assert.Empty(_walker.Walk(Document([]), [primitive]));
        Assert.Equal([primitive], _types.Formatted);
        Assert.Equal(0, _references.Reads);
    }

    [Fact]
    public void ARootAndTheTypesBelowItAreVisitedDepthFirstInTheOrderTheyAreMet()
    {
        var document = Document([Tree(0), Tree(1, 2), Tree(2), Tree(3, 1, 0)]);

        Assert.Equal([3, 1, 2, 0], _walker.Walk(document, [new WitTypeReference.Defined(3)]));
    }

    // Two roots, and a type below two types, are each read once: the visit is of a graph, not of a tree.
    [Fact]
    public void ATypeReachedTwiceIsVisitedAndReadOnce()
    {
        var document = Document([Tree(0), Tree(1, 0), Tree(2, 0), Tree(3, 1, 2)]);

        var visited = _walker.Walk(document, [new WitTypeReference.Defined(3), new WitTypeReference.Defined(1)]);

        Assert.Equal([3, 1, 0, 2], visited);
        Assert.Equal(4, _references.Reads);
    }

    [Fact]
    public void APrimitiveBelowATypeIsFormattedNotVisited()
    {
        _references.Primitive = new WitTypeReference.Primitive("s8");

        Assert.Equal([0], _walker.Walk(Document([Tree(0, -1)]), [new WitTypeReference.Defined(0)]));
        Assert.Equal([new WitTypeReference.Primitive("s8")], _types.Formatted);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(2)]
    public void ATypeThatIsNotInTheDocumentIsRejected(int id) =>
        Invalid(() => _walker.Walk(Document([Tree(0), Tree(1)]), [new WitTypeReference.Defined(id)]), "unknown type");

    [Fact]
    public void AMissingOrMisnumberedDefinitionIsRejected()
    {
        Invalid(() => _walker.Walk(Document([null!]), [new WitTypeReference.Defined(0)]), "unknown type");
        Invalid(() => _walker.Walk(Document([Tree(1)]), [new WitTypeReference.Defined(0)]), "unknown type");
    }

    [Fact]
    public void ATypeThatReachesItselfDirectlyOrThroughOthersIsRejected()
    {
        Invalid(() => _walker.Walk(Document([Tree(0, 0)]), [new WitTypeReference.Defined(0)]), "cycle");
        Invalid(() => _walker.Walk(Document([Tree(0, 1), Tree(1, 0)]), [new WitTypeReference.Defined(0)]), "cycle");
    }

    private static WitTypeDefinition Tree(int id, params int[] children) =>
        Type(id, null, "{\"c\":[" + string.Join(",", children) + "]}");

    private sealed class Children : IWitWorkerTypeReferenceReader
    {
        public int Reads { get; private set; }

        // When set, a child of -1 reads as this reference.
        public WitTypeReference? Primitive { get; set; }

        public ImmutableArray<WitTypeReference> Read(JsonElement kind)
        {
            Reads++;
            return [.. kind.GetProperty("c").EnumerateArray().Select(child => child.GetInt32() is -1 && Primitive is not null
                ? Primitive
                : new WitTypeReference.Defined(child.GetInt32()))];
        }
    }

    private sealed class Formats : IWitTypeIdentityFormatter
    {
        public List<WitTypeReference> Formatted { get; } = [];

        public string Format(WitDocument document, WitTypeReference reference)
        {
            Formatted.Add(reference);
            return "formatted";
        }
    }
}
