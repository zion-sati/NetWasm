// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Reachability;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Tests;

// A delegate type's Invoke, instantiated for the type: what InvokeMethodHandle<T> names and DynamicInvoke through
// Delegate runs. A type that is no concrete delegate type has none.
public sealed class DelegateInvokeMethodsTests
{
    private static readonly AssemblyIdentity Library = new("Library");
    private static readonly EntityKey InstanceInvoke = new(Library, 0x06000001);
    private static readonly EntityKey StaticInvoke = new(Library, 0x06000002);
    private static readonly EntityKey OtherInvoke = new(Library, 0x06000003);
    private static readonly CliTypeIdentity Handler = CliTypeIdentity.Named(Library, "Sample", "Handler", false);
    private static readonly CliTypeIdentity Generic = CliTypeIdentity.Named(Library, "Sample", "Handler`1", false);

    [Fact]
    public void AConcreteDelegateTypeResolvesItsOneInstanceInvoke()
    {
        var instances = new Instances();
        var invokes = Methods(instances, [StaticInvoke, InstanceInvoke]);

        Assert.Same(instances.Resolved, invokes.Resolve(Handler));
        Assert.Equal(InstanceInvoke.MetadataToken, instances.Requested);
        Assert.Empty(instances.Context!.Value.TypeArguments);
    }

    [Fact]
    public void AnInstantiatedDelegateTypeResolvesInvokeOverItsTypeArguments()
    {
        var instances = new Instances();
        var closed = CliTypeIdentity.GenericInstantiation(Generic, [Handler]);

        Assert.Same(instances.Resolved, Methods(instances, [InstanceInvoke]).Resolve(closed));
        Assert.Equal([Handler], instances.Context!.Value.TypeArguments);
    }

    // An array, an open instantiation, Delegate and MulticastDelegate, and a type without exactly one instance Invoke.
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    public void ATypeThatIsNoConcreteDelegateTypeHasNoInvoke(int shape)
    {
        var instances = new Instances();
        var (type, methods) = shape switch
        {
            0 => (CliTypeIdentity.SzArray(Handler), [InstanceInvoke]),
            1 => (CliTypeIdentity.GenericInstantiation(Generic, [CliTypeIdentity.GenericParameter(false, 0)]),
                [InstanceInvoke]),
            2 => (CliTypeIdentity.Named(Library, "System", "Delegate", false), [InstanceInvoke]),
            3 => (CliTypeIdentity.Named(Library, "System", "MulticastDelegate", false), [InstanceInvoke]),
            4 => (Handler, [StaticInvoke]),
            _ => (Handler, ImmutableArray.Create(InstanceInvoke, OtherInvoke)),
        };

        Assert.Null(Methods(instances, methods).Resolve(type));
        Assert.Null(instances.Requested);
    }

    [Fact]
    public void TheResolversAreRequired()
    {
        var definitions = new Definitions([]);
        var instances = new Instances();
        var symbols = new Symbols();

        Assert.Throws<ArgumentNullException>(() => new DelegateInvokeMethods(null!, definitions, instances, symbols));
        Assert.Throws<ArgumentNullException>(() => new DelegateInvokeMethods(definitions, null!, instances, symbols));
        Assert.Throws<ArgumentNullException>(() => new DelegateInvokeMethods(definitions, definitions, null!, symbols));
        Assert.Throws<ArgumentNullException>(() => new DelegateInvokeMethods(definitions, definitions, instances, null!));
        var invokes = new DelegateInvokeMethods(definitions, definitions, instances, symbols);
        Assert.Throws<ArgumentNullException>(() => new DelegateMetadataReachability(null!, new AnyDelegate(), invokes));
        Assert.Throws<ArgumentNullException>(() => new DelegateMetadataReachability(new NoIntrinsics(), null!, invokes));
        Assert.Throws<ArgumentNullException>(() =>
            new DelegateMetadataReachability(new NoIntrinsics(), new AnyDelegate(), null!));
        Assert.Throws<ArgumentNullException>(() =>
            new DelegateMetadataReachability(new NoIntrinsics(), new AnyDelegate(), invokes).AddDescriptors(null!));
    }

    private static DelegateInvokeMethods Methods(Instances instances, ImmutableArray<EntityKey> methods)
    {
        var definitions = new Definitions(methods);
        return new(definitions, definitions, instances, new Symbols());
    }

    private sealed class Definitions(ImmutableArray<EntityKey> methods) : ITypeDefinitionResolver, IMethodRepository
    {
        public TypeDefinitionModel ResolveTypeIdentity(CliTypeIdentity identity) =>
            new(new EntityKey(Library, 0x02000001), "", identity.FullName ?? "", false, [], methods);

        public MethodDefinitionModel GetMethod(EntityKey key) => new(key, new EntityKey(Library, 0x02000001), "Invoke",
            key == StaticInvoke, MethodSignatureModel.Create(CliValueKind.Void), 0);
    }

    private sealed class Instances : IMethodInstanceResolver
    {
        internal MethodInstanceModel Resolved { get; } = new(
            new MethodDefinitionModel(InstanceInvoke, new EntityKey(Library, 0x02000001), "Invoke", false,
                MethodSignatureModel.Create(CliValueKind.Void), 0),
            Handler,
            [],
            MethodSignatureModel.Create(CliValueKind.Void));

        internal int? Requested { get; private set; }

        internal CliGenericContext? Context { get; private set; }

        public MethodInstanceModel ResolveMethodInstance(
            AssemblyIdentity source, int metadataToken, string methodDisplayName, int ilOffset,
            CliGenericContext? genericContext = null)
        {
            Requested = metadataToken;
            Context = genericContext;
            return Resolved;
        }
    }

    private sealed class Symbols : ISymbolFormatter
    {
        public string Format(EntityKey key) => "Sample.Handler";

        public string Format(MethodDefinitionModel method) => method.Name;
    }

    private sealed class AnyDelegate : IDelegateTypeRecognizer
    {
        public bool Recognize(CliTypeIdentity type) => true;
    }

    private sealed class NoIntrinsics : IRuntimeIntrinsicRegistry
    {
        public bool TryGetIntrinsic(EntityKey method, out RuntimeIntrinsic intrinsic)
        {
            intrinsic = default;
            return false;
        }
    }
}
