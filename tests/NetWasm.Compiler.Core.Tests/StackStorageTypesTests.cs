// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Core.Tests;

public sealed class StackStorageTypesTests
{
    private static readonly AssemblyIdentity Assembly = new("Storage");
    private static readonly CliTypeIdentity I4 = CliTypeIdentity.Primitive("i4", CliValueKind.I4);
    private static readonly CliTypeIdentity U1 = CliTypeIdentity.Primitive("u1", CliValueKind.I4);
    private static readonly CliTypeIdentity State = CliTypeIdentity.Named(Assembly, "Example", "State", true);
    private static readonly CliTypeIdentity Point = CliTypeIdentity.Named(Assembly, "Example", "Point", true);
    private static readonly CliTypeIdentity Shape = CliTypeIdentity.Named(Assembly, "Example", "Shape", false);

    // An enum decoded from another assembly's reference carries no underlying type: its definition's is the answer,
    // the same as for the identity decoded from the definition.
    [Fact]
    public void AnEnumWithoutItsUnderlyingTypeTakesItsDefinitions()
    {
        var definitions = new Definitions();

        Assert.Equal(I4, StackStorageTypes.Of(State, definitions));
        Assert.Equal(I4, StackStorageTypes.Of(State.WithStackStorageType(I4), definitions));
        Assert.Equal(1, definitions.Resolved);
    }

    // Whatever kind the identity has: only the storage type itself says that the definition was read.
    [Fact]
    public void AnEnumOfAKindWithoutItsUnderlyingTypeTakesItsDefinitions() =>
        Assert.Equal(I4, StackStorageTypes.Of(State.WithStackKind(CliValueKind.I4), new Definitions()));

    // An identity's own storage type wins without a lookup; types that are neither enums nor carry one have none.
    [Fact]
    public void OtherTypesHaveNoneOrTheirOwn()
    {
        var definitions = new Definitions();

        Assert.Equal(U1, StackStorageTypes.Of(Point.WithStackStorageType(U1), definitions));
        Assert.Null(StackStorageTypes.Of(I4, definitions));
        Assert.Null(StackStorageTypes.Of(Shape, definitions));
        Assert.Null(StackStorageTypes.Of(CliTypeIdentity.SzArray(State), definitions));
        Assert.Null(StackStorageTypes.Of(CliTypeIdentity.FromStackKind(CliValueKind.V128), definitions));
        Assert.Equal(0, definitions.Resolved);
        Assert.Null(StackStorageTypes.Of(Point, definitions));
        Assert.Equal(1, definitions.Resolved);
    }

    // The two identities of an enum are one afterwards; any other type stays the identity it was.
    [Fact]
    public void ASettledTypeHasItsStorage()
    {
        var definitions = new Definitions();

        Assert.Same(I4, StackStorageTypes.Settle(State, definitions).StackStorageType);
        Assert.Equal(CliValueKind.I4, StackStorageTypes.Settle(State, definitions).StackKind);
        Assert.Same(I4, StackStorageTypes.Settle(State.WithStackStorageType(I4), definitions).StackStorageType);
        Assert.Same(Point, StackStorageTypes.Settle(Point, definitions));
        Assert.Same(Shape, StackStorageTypes.Settle(Shape, definitions));
    }

    private sealed class Definitions : ITypeDefinitionResolver
    {
        public int Resolved { get; private set; }

        public TypeDefinitionModel ResolveTypeIdentity(CliTypeIdentity identity)
        {
            Resolved++;
            return identity.FullName switch
            {
                "Example.State" => new(new(Assembly, 0x02000002), "Example", "State", true, [], [])
                { IsEnum = true, EnumUnderlyingType = I4 },
                "Example.Point" => new(new(Assembly, 0x02000003), "Example", "Point", true, [], []),
                _ => throw new KeyNotFoundException(identity.CanonicalName),
            };
        }
    }
}
