// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Constants;

// A type's chain by definition, the type first and System.Object last, read only as far as the caller goes.
public sealed class BaseTypeChainReaderTests
{
    private static readonly AssemblyIdentity Assembly = new("ChainFixture");
    private static readonly CliTypeIdentity Object = CliTypeIdentity.FromStackKind(CliValueKind.ManagedReference);
    private static readonly CliTypeIdentity Middle = CliTypeIdentity.Named(Assembly, "Fixture", "Middle", false);
    private static readonly CliTypeIdentity Derived = CliTypeIdentity.Named(Assembly, "Fixture", "Derived", false);
    private static readonly CliTypeIdentity Generic = CliTypeIdentity.Named(Assembly, "Fixture", "Box`1", false);
    private static readonly CliTypeIdentity BoxOfInt =
        CliTypeIdentity.GenericInstantiation(Generic, [CliTypeIdentity.FromStackKind(CliValueKind.I4)]);
    private static readonly CliTypeIdentity BoxOfObject = CliTypeIdentity.GenericInstantiation(Generic, [Object]);
    private static readonly CliTypeIdentity IntBox = CliTypeIdentity.Named(Assembly, "Fixture", "IntBox", false);
    private static readonly EntityKey ObjectKey = new(Assembly, 0x02000001);
    private static readonly EntityKey MiddleKey = new(Assembly, 0x02000002);
    private static readonly EntityKey DerivedKey = new(Assembly, 0x02000003);
    private static readonly EntityKey GenericKey = new(Assembly, 0x02000004);
    private static readonly EntityKey IntBoxKey = new(Assembly, 0x02000005);

    [Fact]
    public void AChainRunsFromTheTypeToObject() =>
        Assert.Equal([DerivedKey, MiddleKey, ObjectKey], Reader(new BaseTypes()).Read(Derived));

    [Fact]
    public void ObjectIsItsOwnChain() => Assert.Equal([ObjectKey], Reader(new BaseTypes()).Read(Object));

    // A base type that is an instantiation reads as its generic type's definition, whatever its type arguments.
    [Fact]
    public void AnInstantiatedBaseTypeReadsAsItsDefinition()
    {
        Assert.Equal([IntBoxKey, GenericKey, ObjectKey], Reader(new BaseTypes()).Read(IntBox));
        Assert.Equal([GenericKey, ObjectKey], Reader(new BaseTypes()).Read(BoxOfObject));
    }

    // A caller that stops at the type resolves no base type.
    [Fact]
    public void ACallerThatStopsEarlyResolvesNoFurther()
    {
        var baseTypes = new BaseTypes();
        Assert.Equal(DerivedKey, Reader(baseTypes).Read(Derived).First());
        Assert.Equal(0, baseTypes.Resolved);
        Assert.Equal([DerivedKey, MiddleKey], Reader(baseTypes).Read(Derived).Take(2));
        Assert.Equal(1, baseTypes.Resolved);
    }

    // The type is required at once, before any key is read.
    [Fact]
    public void AMissingTypeFailsWhenAsked() =>
        Assert.Throws<ArgumentNullException>(() => Reader(new BaseTypes()).Read(null!));

    private static BaseTypeChainReader Reader(BaseTypes baseTypes) => new(baseTypes, new Definitions());

    private sealed class BaseTypes : IBaseTypeResolver
    {
        public int Resolved { get; private set; }

        public CliTypeIdentity? Resolve(CliTypeIdentity type)
        {
            Resolved++;
            return type == Derived ? Middle : type == IntBox ? BoxOfInt : type == Object ? null : Object;
        }
    }

    private sealed class Definitions : ITypeDefinitionResolver
    {
        public TypeDefinitionModel ResolveTypeIdentity(CliTypeIdentity identity)
        {
            var key = identity == Derived ? DerivedKey
                : identity == Middle ? MiddleKey
                : identity == IntBox ? IntBoxKey
                : identity == BoxOfInt || identity == BoxOfObject ? GenericKey
                : ObjectKey;
            return new(key, "Fixture", identity.CanonicalName, false, ImmutableArray<EntityKey>.Empty, ImmutableArray<EntityKey>.Empty);
        }
    }
}
