// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Delegates;
using NetWasm.Compiler.Analysis.KnownArguments;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.IntermediateRepresentation.Identity;
using NetWasm.Compiler.Core.Types;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Tests.Analysis.KnownArguments;

using static KnownArgumentTestKit;

// Compare's Invoke takes two values. A static method of two is open, a static method of three closes over its first,
// and an instance method of two takes the target as its this; the last two load the target from Delegate._target, and a
// value type's instance method takes it unboxed.
public sealed class KnownDelegateCallResolverTests
{
    private static readonly EntityKey Target = new(Assembly, 0x04000002);

    [Fact]
    public void AMethodThatBindsTheInvokeIsCalledDirectly()
    {
        var open = Method("Open", 50, 2);
        var closed = Method("Closed", 51, 3);
        var instance = Method("Instance", 52, 2, isStatic: false, declaringType: Square);
        var valueInstance = Method("Instance", 52, 2, isStatic: false, declaringType: Point);
        var types = new Types();
        var resolver = Resolver(types);

        Assert.Equal(new KnownDelegateCall(open, null), resolver.Resolve(Bound(open), Invoke));
        Assert.Equal(0, types.Finds);
        Assert.Equal(new KnownDelegateCall(closed, Target), resolver.Resolve(Bound(closed), Invoke));
        Assert.Equal(new KnownDelegateCall(instance, Target), resolver.Resolve(Bound(instance), Invoke));
        Assert.Equal(new KnownDelegateCall(valueInstance, Target, Point), resolver.Resolve(Bound(valueInstance), Invoke));
        // System.Delegate's field is looked up once.
        Assert.Equal(1, types.Finds);
    }

    // A value type's target is unboxed into a reference, which null cannot stand for.
    [Fact]
    public void AMethodThatNeverReadsItsTargetNeedsNone()
    {
        var closed = Method("Closed", 51, 3);
        var instance = Method("Instance", 52, 2, isStatic: false, declaringType: Square);
        var valueInstance = Method("ValueInstance", 53, 2, isStatic: false, declaringType: Point);
        var resolver = Resolver(new Types(), closed, instance, valueInstance);

        Assert.Equal(new KnownDelegateCall(closed, Target, ReadsTarget: false), resolver.Resolve(Bound(closed), Invoke));
        Assert.Equal(new KnownDelegateCall(instance, Target, ReadsTarget: false), resolver.Resolve(Bound(instance), Invoke));
        Assert.Equal(new KnownDelegateCall(valueInstance, Target, Point), resolver.Resolve(Bound(valueInstance), Invoke));
    }

    [Theory]
    [InlineData("NotInvoke")]
    [InlineData("NoBody")]
    [InlineData("RuntimeAsync")]
    [InlineData("NullableInstance")]
    [InlineData("OpenType")]
    [InlineData("OpenMethod")]
    [InlineData("Handled")]
    [InlineData("NoBinding")]
    public void AMethodNotToCallDirectlyIsDeclined(string fact)
    {
        var method = Method("Open", 50, 2);
        var value = fact switch
        {
            "NoBody" => method with { Definition = method.Definition with { RelativeVirtualAddress = 0 } },
            "RuntimeAsync" => method with { Definition = method.Definition with { IsRuntimeAsync = true } },
            "NullableInstance" => Method("Instance", 52, 2, isStatic: false, declaringType: CliTypeIdentity.GenericInstantiation(
                CliTypeIdentity.Named(Assembly, "System", "Nullable`1", true), [Point])),
            "OpenType" => method with
            {
                DeclaringType = CliTypeIdentity.GenericInstantiation(CliTypeIdentity.Named(Assembly, "Fixture", "Holder`1", false),
                    [CliTypeIdentity.GenericParameter(false, 0)]),
            },
            "OpenMethod" => method with { MethodArguments = [CliTypeIdentity.GenericParameter(true, 0)] },
            "Handled" => Method("Intrinsic", IntrinsicToken, 2),
            "NoBinding" => Method("One", 53, 1),
            _ => method,
        };

        Assert.Null(Resolver(new Types()).Resolve(Bound(value), fact == "NotInvoke" ? DelegateConstructor : Invoke));
    }

    [Fact]
    public void RejectsMissingDependenciesAndInputs()
    {
        var methods = new DelegateMethods();
        var bindings = Bindings();
        var handled = new CompilerHandledCallClassifier(new Intrinsics());
        var nullables = new NullableTypeResolver();
        var receivers = new Receivers();
        var types = new Types();
        var fields = new Fields();

        Assert.Throws<ArgumentNullException>(() => new KnownDelegateCallResolver(null!, bindings, handled, nullables, receivers, types, fields));
        Assert.Throws<ArgumentNullException>(() => new KnownDelegateCallResolver(methods, null!, handled, nullables, receivers, types, fields));
        Assert.Throws<ArgumentNullException>(() => new KnownDelegateCallResolver(methods, bindings, null!, nullables, receivers, types, fields));
        Assert.Throws<ArgumentNullException>(() => new KnownDelegateCallResolver(methods, bindings, handled, null!, receivers, types, fields));
        Assert.Throws<ArgumentNullException>(() => new KnownDelegateCallResolver(methods, bindings, handled, nullables, null!, types, fields));
        Assert.Throws<ArgumentNullException>(() => new KnownDelegateCallResolver(methods, bindings, handled, nullables, receivers, null!, fields));
        Assert.Throws<ArgumentNullException>(() => new KnownDelegateCallResolver(methods, bindings, handled, nullables, receivers, types, null!));
        var resolver = Resolver(types);
        Assert.Throws<ArgumentNullException>(() => resolver.Resolve(null!, Invoke));
        Assert.Throws<ArgumentNullException>(() => resolver.Resolve(Bound(Method("Open", 50, 2)), null!));
    }

    private static KnownDelegateObject Bound(MethodInstanceModel method) => new(Comparison, method);

    private static KnownDelegateCallResolver Resolver(Types types, params MethodInstanceModel[] unread) =>
        new(new DelegateMethods(), Bindings(), new CompilerHandledCallClassifier(new Intrinsics()), new NullableTypeResolver(),
            new Receivers(unread), types, new Fields());

    private static DelegateBindingPlanner Bindings() => new(new NoRelationships(), new ManagedMethodIdentityFactory());

    // Every method but the ones given reads its first argument.
    private sealed class Receivers(params MethodInstanceModel[] unread) : IFirstArgumentReadDetector
    {
        public bool Reads(MethodInstanceModel method) => !unread.Contains(method);
    }

    // Every value of the kit's methods is an object, so each binds by identity and needs no relationship.
    private sealed class NoRelationships : ITypeRelationshipClassifier
    {
        public TypeRelationship Classify(CliTypeIdentity candidate, CliTypeIdentity target) => default;
    }

    // System.Delegate, with the method's id before the target.
    private sealed class Types : ITypeFinder
    {
        internal int Finds { get; private set; }

        public TypeDefinitionModel FindType(string fullName, string feature)
        {
            Finds++;
            Assert.Equal("System.Delegate", fullName);
            return new(new EntityKey(Assembly, 0x02000009), "System", "Delegate", false, [new(Assembly, 0x04000001), Target], []);
        }
    }

    private sealed class Fields : IFieldRepository
    {
        public FieldDefinitionModel GetField(EntityKey key) =>
            new(key, new EntityKey(Assembly, 0x02000009), key == Target ? "_target" : "MethodId",
                key == Target ? CliValueKind.ManagedReference : CliValueKind.I4, false);
    }
}
