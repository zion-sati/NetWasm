// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;
using NetWasm.Compiler.Analysis.FreshObjects;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Types;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Tests.Analysis.KnownArguments;

namespace NetWasm.Compiler.Tests.Analysis.FreshObjects;

using static KnownArgumentTestKit;

public sealed class DelegateConstructorStoreReaderTests
{
    private static readonly EntityKey Target = new(Assembly, 0x04000002);
    private static readonly EntityKey MethodId = new(Assembly, 0x04000001);
    private static readonly ImmutableArray<ConstructorFieldStore> Written = [new(MethodId, Shape, 7, null)];

    private readonly Others _others = new(Written);
    private readonly DelegateClass _class = new();

    private DelegateConstructorStoreReader Reader() => new(_others, new DelegateMethods(), _class, _class);

    [Fact]
    public void ADelegateHoldsTheTargetAndTheMethodGiven()
    {
        var reader = Reader();
        Assert.Equal(0, _class.Finds);

        var stores = reader.Read(DelegateConstructor)!.Value;

        Assert.Equal([new(Target, Object, 0, null), new(MethodId, Object, 1, null)], stores);
        Assert.Equal(stores, reader.Read(DelegateConstructor)!.Value);
        // System.Delegate is looked up once.
        Assert.Equal(1, _class.Finds);
        Assert.Empty(_others.Asked);
    }

    [Fact]
    public void AnyOtherConstructorIsReadAsBefore()
    {
        var constructor = Method(".ctor", 5, 2, isStatic: false, declaringType: Circle, returns: false);

        Assert.Equal(Written, Reader().Read(constructor)!.Value);
        Assert.Equal([constructor, Invoke], new[] { _others.Asked[0], Asked(Invoke) });
        Assert.Equal(0, _class.Finds);
    }

    [Fact]
    public void MissingArgumentsAreRefused()
    {
        var methods = new DelegateMethods();
        Assert.Throws<ArgumentNullException>(() => new DelegateConstructorStoreReader(null!, methods, _class, _class));
        Assert.Throws<ArgumentNullException>(() => new DelegateConstructorStoreReader(_others, null!, _class, _class));
        Assert.Throws<ArgumentNullException>(() => new DelegateConstructorStoreReader(_others, methods, null!, _class));
        Assert.Throws<ArgumentNullException>(() => new DelegateConstructorStoreReader(_others, methods, _class, null!));
        Assert.Throws<ArgumentNullException>(() => Reader().Read(null!));
    }

    private MethodInstanceModel Asked(MethodInstanceModel method)
    {
        Reader().Read(method);
        return _others.Asked[^1];
    }

    private sealed class Others(ImmutableArray<ConstructorFieldStore> stores) : IConstructorFieldStoreReader
    {
        internal List<MethodInstanceModel> Asked { get; } = [];

        public ImmutableArray<ConstructorFieldStore>? Read(MethodInstanceModel constructor)
        {
            Asked.Add(constructor);
            return stores;
        }
    }

    // System.Delegate, with the method's id before the target.
    private sealed class DelegateClass : ITypeFinder, IFieldRepository
    {
        internal int Finds { get; private set; }

        public TypeDefinitionModel FindType(string fullName, string feature)
        {
            Finds++;
            Assert.Equal("System.Delegate", fullName);
            return new(new EntityKey(Assembly, 0x02000009), "System", "Delegate", false, [MethodId, Target], []);
        }

        public FieldDefinitionModel GetField(EntityKey key) =>
            new(key, new EntityKey(Assembly, 0x02000009), key == Target ? "_target" : "MethodId", CliValueKind.ManagedReference, false)
            {
                SignatureType = Object,
            };
    }
}
