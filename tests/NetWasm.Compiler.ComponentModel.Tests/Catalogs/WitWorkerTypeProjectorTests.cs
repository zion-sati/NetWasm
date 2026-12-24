// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ComponentModel.Catalogs;
using static NetWasm.Compiler.ComponentModel.Tests.Catalogs.WitWorkerFixtures;

namespace NetWasm.Compiler.ComponentModel.Tests.Catalogs;

// The projector over fakes of its four actors: what each is given and what the projection returns.
public sealed class WitWorkerTypeProjectorTests
{
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void ConstructorRejectsMissingDependency(int missing)
    {
        var fakes = new Fakes();
        Assert.Throws<ArgumentNullException>(() => new WitWorkerTypeProjector(
            missing == 0 ? null! : fakes, missing == 1 ? null! : fakes, missing == 2 ? null! : fakes, missing == 3 ? null! : fakes));
    }

    [Fact]
    public void ADocumentIsRequired() =>
        Assert.Throws<ArgumentNullException>(() => Projector(new Fakes()).Project(null!, []));

    [Fact]
    public void TheInventoriesMustBeGivenAndNothingIsAskedWithoutThem()
    {
        var fakes = new Fakes();
        var document = Document([]);

        Invalid(() => Projector(fakes).Project(document with { Types = default }, []), "explicit inventories");
        Invalid(() => Projector(fakes).Project(document with { Interfaces = default }, []), "explicit inventories");
        Invalid(() => Projector(fakes).Project(document, default), "explicit inventories");
        Assert.Empty(fakes.Calls);
    }

    [Fact]
    public void TheExportsRootsAreWalkedThenTheClosureIsCheckedAndDefined()
    {
        var fakes = new Fakes();
        var document = Document([]);
        var exports = ImmutableArray.Create(Export(new("defined", null, 4)));

        var projected = Projector(fakes).Project(document, exports);

        Assert.Equal(["roots", "walk", "validate", "define"], fakes.Calls);
        Assert.Equal(exports, fakes.ReadFrom);
        Assert.Equal(fakes.Roots, fakes.WalkedFrom);
        Assert.Same(document, fakes.WalkedIn);
        Assert.Equal(fakes.Closure, fakes.Validated);
        Assert.Equal(fakes.Closure, fakes.Defined);
        Assert.Equal(fakes.Definitions, projected);
    }

    [Fact]
    public void ARejectedClosureIsNeitherCheckedNorDefined()
    {
        var fakes = new Fakes { WalkFails = true };

        Assert.Throws<InvalidOperationException>(() => Projector(fakes).Project(Document([]), []));
        Assert.Equal(["roots", "walk"], fakes.Calls);
    }

    private static WitWorkerTypeProjector Projector(Fakes fakes) => new(fakes, fakes, fakes, fakes);

    private sealed class Fakes : IWitWorkerRootReader, IWitWorkerTypeClosureWalker, IWitWorkerHandleValidator, IWitWorkerTypeDefiner
    {
        public List<string> Calls { get; } = [];

        public bool WalkFails { get; init; }

        public ImmutableArray<WitTypeReference> Roots { get; } = [new WitTypeReference.Defined(4)];

        public ImmutableArray<int> Closure { get; } = [4, 2];

        public ImmutableArray<WitWorkerTypeDefinition> Definitions { get; } = [new(2, null, default, null)];

        public ImmutableArray<WitWorkerExport> ReadFrom { get; private set; }

        public ImmutableArray<WitTypeReference> WalkedFrom { get; private set; }

        public WitDocument? WalkedIn { get; private set; }

        public ImmutableArray<int> Validated { get; private set; }

        public ImmutableArray<int> Defined { get; private set; }

        public ImmutableArray<WitTypeReference> Read(ImmutableArray<WitWorkerExport> exports)
        {
            Calls.Add("roots");
            ReadFrom = exports;
            return Roots;
        }

        public ImmutableArray<int> Walk(WitDocument document, ImmutableArray<WitTypeReference> roots)
        {
            Calls.Add("walk");
            WalkedIn = document;
            WalkedFrom = roots;
            return WalkFails ? throw new InvalidOperationException() : Closure;
        }

        public void Validate(WitDocument document, ImmutableArray<int> typeIds)
        {
            Calls.Add("validate");
            Validated = typeIds;
        }

        public ImmutableArray<WitWorkerTypeDefinition> Define(WitDocument document, ImmutableArray<int> typeIds)
        {
            Calls.Add("define");
            Defined = typeIds;
            return Definitions;
        }
    }
}
