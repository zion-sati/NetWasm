// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Diagnostics.CodeAnalysis;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.KnownArguments;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Tests.Analysis.KnownArguments;

using static KnownArgumentTestKit;

// Outer (public) holds Cache (nested private), which holds Deep (nested private), and Open, a generic nested private
// type. F, a public static field of Cache, can be named only from Outer's nest; P, a public static field of the public
// Exposed, from anywhere, and R, a private static one of Exposed, from Exposed alone; X, another private static field of
// Exposed, is returned by an UnsafeAccessor. G, a public static field of Inner, a public type nested in Cache, can be named
// only from Outer's nest too.
public sealed class CachedDelegateFieldClassifierTests
{
    private const int Public = 0x1;
    private const int NestedPublic = 0x2;
    private const int NestedPrivate = 0x3;
    private static readonly EntityKey Outer = new(Assembly, 0x02000010);
    private static readonly EntityKey Cache = new(Assembly, 0x02000011);
    private static readonly EntityKey Deep = new(Assembly, 0x02000012);
    private static readonly EntityKey Open = new(Assembly, 0x02000013);
    private static readonly EntityKey Exposed = new(Assembly, 0x02000014);
    private static readonly EntityKey Inner = new(Assembly, 0x02000015);
    private static readonly EntityKey F = new(Assembly, 0x04000010);
    private static readonly EntityKey P = new(Assembly, 0x04000011);
    private static readonly EntityKey Q = new(Assembly, 0x04000012);
    private static readonly EntityKey R = new(Assembly, 0x04000013);
    private static readonly EntityKey I = new(Assembly, 0x04000014);
    private static readonly EntityKey X = new(Assembly, 0x04000015);
    private static readonly EntityKey G = new(Assembly, 0x04000016);
    private static readonly EntityKey C = new(Assembly, 0x04000017);
    private static readonly MethodInstanceModel Target = Method("Target", 50, 2);
    private static readonly MethodInstanceModel Other = Method("Other", 51, 2);

    [Fact]
    public void AFieldEveryWriteOfWhichMakesOneDelegateHoldsOnlyIt()
    {
        var program = new Program();
        program.In(Outer, Stores(F, Target), Body(Method("Reads", 64, 0, returns: false),
            Load(F, 0), Row(CilOperation.Pop, 1), Row(CilOperation.Return, 0)));
        program.In(Cache, Stores(F, Target, token: 62));
        // A store may name the field by its instance, as a generic owner's body does.
        program.In(Inner, Body(Method("Instance", 65, 0, returns: false),
            Row(CilOperation.LoadNull, 0), Calls(CilOperation.LoadFunction, Target, 1), Calls(CilOperation.NewObject, DelegateConstructor, 2),
            Row(CilOperation.StoreStaticField, 2, new CilOperand.FieldInstance(new FieldInstanceModel(new FieldTable().GetField(G),
                CliTypeIdentity.Named(Assembly, "Fixture", "Inner", false), Object))),
            Row(CilOperation.Return, 0)));
        var classifier = program.Classifier();

        Assert.True(classifier.HoldsOnly(new CilOperand.Entity(F), DelegateConstructor, Target));
        Assert.True(classifier.HoldsOnly(new CilOperand.Entity(G), DelegateConstructor, Target));
        Assert.False(classifier.HoldsOnly(new CilOperand.Entity(F), DelegateConstructor, Other));
        Assert.False(classifier.HoldsOnly(new CilOperand.Entity(F), Method(".ctor", 73, 2, isStatic: false, declaringType: Square, returns: false), Target));
        // The nest is read once, whatever is asked of it.
        Assert.Equal(4, program.Reads);
    }

    [Theory]
    [InlineData("OtherDelegate")]
    [InlineData("Address")]
    [InlineData("InstanceForm")]
    [InlineData("BranchIn")]
    [InlineData("FilterIn")]
    [InlineData("NotNew")]
    [InlineData("Deep")]
    [InlineData("Unreadable")]
    [InlineData("OpenTarget")]
    [InlineData("OpenType")]
    public void AFieldWrittenAnyOtherWayHoldsNothingKnown(string fact)
    {
        var program = new Program();
        program.In(Outer, Stores(F, Target));
        var method = Method("Writes", 63, 0, returns: false);
        switch (fact)
        {
            case "OtherDelegate":
                program.In(Outer, Stores(F, Other, token: 63));
                break;
            case "Address":
                program.In(Outer, Body(method, Row(CilOperation.LoadStaticFieldAddress, 0, new CilOperand.Entity(F)),
                    Row(CilOperation.Pop, 1), Row(CilOperation.Return, 0)));
                break;
            case "InstanceForm":
                program.In(Outer, Body(method, Row(CilOperation.LoadNull, 0), Row(CilOperation.LoadNull, 1),
                    Row(CilOperation.StoreField, 2, new CilOperand.Entity(F)), Row(CilOperation.Return, 0)));
                break;
            case "BranchIn":
                program.In(Outer, Body(method,
                    Row(CilOperation.LoadNull, 0), Calls(CilOperation.LoadFunction, Target, 1), Calls(CilOperation.NewObject, DelegateConstructor, 2),
                    Row(CilOperation.Duplicate, 1), Row(CilOperation.StoreStaticField, 2, new CilOperand.Entity(F)), Row(CilOperation.Pop, 1),
                    Row(CilOperation.Return, 0), Row(CilOperation.Branch, 1, new CilOperand.BranchTarget(3))));
                break;
            case "FilterIn":
                program.In(Outer, Stores(F, Target, token: 63) with
                {
                    ExceptionRegions = [new(CilExceptionRegionKind.Filter, 5, 1, 6, 1, null, 3)],
                });
                break;
            case "OpenType":
                program.In(Outer, Stores(F, Target with { DeclaringType = CliTypeIdentity.GenericParameter(false, 0) }, token: 63));
                break;
            case "NotNew":
                program.In(Outer, Body(method, Row(CilOperation.LoadNull, 0), Row(CilOperation.StoreStaticField, 1, new CilOperand.Entity(F)),
                    Row(CilOperation.Return, 0)));
                break;
            case "Deep":
                program.In(Deep, Stores(F, Other, token: 63));
                break;
            case "Unreadable":
                program.Unreadable(Outer, method);
                break;
            default:
                program.In(Outer, Stores(F, Target with { MethodArguments = [CliTypeIdentity.GenericParameter(true, 0)] }, token: 63));
                break;
        }

        // Neither the first delegate written nor the last is the one the field holds.
        var classifier = program.Classifier();
        Assert.False(classifier.HoldsOnly(new CilOperand.Entity(F), DelegateConstructor, Target));
        Assert.False(classifier.HoldsOnly(new CilOperand.Entity(F), DelegateConstructor, Other));
    }

    // A field of an object, stored with the object loaded twice: once to store in, once to make the delegate over.
    [Theory]
    [InlineData("kept in a local", true)]
    [InlineData("left on the stack", true)]
    [InlineData("stored alone", true)]
    [InlineData("through a parent", true)]
    [InlineData("read elsewhere", true)]
    [InlineData("over another object", false)]
    [InlineData("over another's parent", false)]
    [InlineData("over null", false)]
    [InlineData("into what is not loaded", false)]
    [InlineData("entered between the loads", false)]
    [InlineData("stored from a local", false)]
    [InlineData("its address is taken", false)]
    public void AnObjectsFieldHoldsADelegateOverThatObject(string way, bool holds)
    {
        (CilOperation, CilOperand?, int) Closure(int height, int local = 0) => Row(CilOperation.LoadLocal, height, new CilOperand.Index(local));
        (CilOperation, CilOperand?, int) Parent(int height, EntityKey field) => Row(CilOperation.LoadField, height, new CilOperand.Entity(field));
        var store = Row(CilOperation.StoreField, 2, new CilOperand.Entity(C));
        var copy = Row(CilOperation.Duplicate, 2);
        (CilOperation, CilOperand?, int)[] made = [Calls(CilOperation.LoadFunction, Target, 2), Calls(CilOperation.NewObject, DelegateConstructor, 3)];
        (CilOperation, CilOperand?, int)[] code = way switch
        {
            "kept in a local" => [Closure(0), Closure(1), .. made, copy, Row(CilOperation.StoreLocal, 3, new CilOperand.Index(1)), store],
            "left on the stack" => [Closure(0), Closure(1), .. made, copy, store],
            "through a parent" => [Closure(0), Parent(1, I), Closure(1), Parent(2, I), .. made, store],
            "read elsewhere" => [Closure(0), Parent(1, C), Row(CilOperation.Pop, 1), Closure(0), Closure(1), .. made, store],
            "over another object" => [Closure(0), Closure(1, 1), .. made, store],
            "over another's parent" => [Closure(0), Parent(1, I), Closure(1), Parent(2, P), .. made, store],
            "over null" => [Closure(0), Row(CilOperation.LoadNull, 1), .. made, store],
            "into what is not loaded" => [Row(CilOperation.LoadNull, 0), Closure(1), .. made, store],
            "entered between the loads" => [Closure(0), Closure(1), .. made, store, Row(CilOperation.Branch, 0, new CilOperand.BranchTarget(1))],
            "stored from a local" => [Closure(0), Closure(1), .. made, Row(CilOperation.StoreLocal, 2, new CilOperand.Index(1)), store],
            "its address is taken" => [Closure(0), Closure(1), .. made, store, Closure(0), Row(CilOperation.LoadFieldAddress, 1, new CilOperand.Entity(C))],
            _ => [Closure(0), Closure(1), .. made, store],
        };
        var program = new Program();
        program.In(Outer, Body(Method("Keeps", 66, 0, returns: false), [.. code, Row(CilOperation.Return, 0)]));

        Assert.Equal(holds, program.Classifier().HoldsOnly(new CilOperand.Entity(C), DelegateConstructor, Target));
    }

    // Only a field one nest alone can name is read: one any code can name, one of a generic type that is named without its
    // arguments, or one an UnsafeAccessor exposes is declined; a private field's nest is its own type's.
    [Fact]
    public void OnlyAFieldOneNestCanNameIsRead()
    {
        var program = new Program();
        program.In(Exposed, Stores(P, Target), Stores(R, Target, token: 62), Stores(X, Target, token: 64));
        program.In(Open, Stores(Q, Target, token: 63));
        var classifier = program.Classifier();

        Assert.False(classifier.HoldsOnly(new CilOperand.Entity(P), DelegateConstructor, Target));
        Assert.False(classifier.HoldsOnly(new CilOperand.Entity(Q), DelegateConstructor, Target));
        Assert.False(classifier.HoldsOnly(new CilOperand.Entity(I), DelegateConstructor, Target));
        Assert.True(classifier.HoldsOnly(new CilOperand.Entity(R), DelegateConstructor, Target));
        Assert.False(classifier.HoldsOnly(new CilOperand.Entity(X), DelegateConstructor, Target));
        Assert.Equal([P, Q, R, I, X], program.Exposures.Asked.Distinct().OrderBy(static key => key.MetadataToken));
    }

    [Fact]
    public void RejectsMissingDependenciesAndInputs()
    {
        var program = new Program();
        var fields = new FieldTable();
        var types = new TypeTable(program);
        var methods = new MethodTable(program);
        var nested = new NestedTypeResolver([]);
        var exposures = new Accessors();

        Assert.Throws<ArgumentNullException>(() => new CachedDelegateNestReader(null!, types, methods, nested, exposures, program, Resolver.Instance, new NonFallthroughEntryFinder(), new CachedDelegateWindowFinder()));
        Assert.Throws<ArgumentNullException>(() => new CachedDelegateNestReader(fields, null!, methods, nested, exposures, program, Resolver.Instance, new NonFallthroughEntryFinder(), new CachedDelegateWindowFinder()));
        Assert.Throws<ArgumentNullException>(() => new CachedDelegateNestReader(fields, types, null!, nested, exposures, program, Resolver.Instance, new NonFallthroughEntryFinder(), new CachedDelegateWindowFinder()));
        Assert.Throws<ArgumentNullException>(() => new CachedDelegateNestReader(fields, types, methods, null!, exposures, program, Resolver.Instance, new NonFallthroughEntryFinder(), new CachedDelegateWindowFinder()));
        Assert.Throws<ArgumentNullException>(() => new CachedDelegateNestReader(fields, types, methods, nested, exposures, null!, Resolver.Instance, new NonFallthroughEntryFinder(), new CachedDelegateWindowFinder()));
        Assert.Throws<ArgumentNullException>(() => new CachedDelegateNestReader(fields, types, methods, nested, exposures, program, null!, new NonFallthroughEntryFinder(), new CachedDelegateWindowFinder()));
        Assert.Throws<ArgumentNullException>(() => new CachedDelegateNestReader(fields, types, methods, nested, null!, program, Resolver.Instance, new NonFallthroughEntryFinder(), new CachedDelegateWindowFinder()));
        Assert.Throws<ArgumentNullException>(() => new CachedDelegateNestReader(fields, types, methods, nested, exposures, program, Resolver.Instance, null!, new CachedDelegateWindowFinder()));
        Assert.Throws<ArgumentNullException>(() => new CachedDelegateNestReader(fields, types, methods, nested, exposures, program, Resolver.Instance, new NonFallthroughEntryFinder(), null!));
        Assert.Throws<ArgumentNullException>(() => new CachedDelegateFieldClassifier(null!));
        Assert.Throws<ArgumentNullException>(() => new CachedDelegateReadClassifier(null!));
        var classifier = program.Classifier();
        Assert.Throws<ArgumentNullException>(() => classifier.HoldsOnly(null!, DelegateConstructor, Target));
        Assert.Throws<ArgumentNullException>(() => classifier.HoldsOnly(new CilOperand.Entity(F), null!, Target));
        Assert.Throws<ArgumentNullException>(() => classifier.HoldsOnly(new CilOperand.Entity(F), DelegateConstructor, null!));
    }

    // Nobody can tell a field that stayed null when each load of it goes on to fill it.
    [Theory]
    [InlineData("nothing else", true)]
    [InlineData("a cache in a nested type", true)]
    [InlineData("a load on its own", false)]
    [InlineData("a load on its own in a nested type", false)]
    [InlineData("a load of another field", true)]
    [InlineData("a cache entered part way", false)]
    [InlineData("a body that cannot be read", false)]
    public void AFieldOnlyTheCachingCodeLoadsOnlyCaches(string also, bool onlyCaches)
    {
        var program = new Program();
        program.In(Outer, Caches(F, 61));
        var method = Method("Reads", 63, 0, returns: false);
        switch (also)
        {
            case "a cache in a nested type":
                program.In(Deep, Caches(F, 63));
                break;
            case "a load on its own":
                program.In(Outer, Body(method, Load(F, 0), Row(CilOperation.Pop, 1), Row(CilOperation.Return, 0)));
                break;
            case "a load on its own in a nested type":
                program.In(Deep, Body(method, Load(F, 0), Row(CilOperation.Pop, 1), Row(CilOperation.Return, 0)));
                break;
            case "a load of another field":
                program.In(Outer, Body(method, Load(G, 0), Row(CilOperation.Pop, 1), Row(CilOperation.Return, 0)));
                break;
            case "a cache entered part way":
                program.In(Outer, Caches(F, 63, Row(CilOperation.Branch, 0, new CilOperand.BranchTarget(4))));
                break;
            case "a body that cannot be read":
                program.Unreadable(Outer, method);
                break;
        }
        var nests = program.Nests();

        Assert.Equal(onlyCaches, new CachedDelegateReadClassifier(nests).OnlyCaches(new CilOperand.Entity(F)));
        Assert.Equal(also != "a body that cannot be read", new CachedDelegateFieldClassifier(nests).HoldsOnly(new CilOperand.Entity(F), DelegateConstructor, Target));
    }

    [Fact]
    public void AFieldOthersCanNameMayBeLoadedAnywhere()
    {
        var program = new Program();
        program.In(Outer, Caches(P, 61));
        program.In(Exposed, Caches(X, 62), Caches(R, 63));
        var classifier = new CachedDelegateReadClassifier(program.Nests());

        Assert.False(classifier.OnlyCaches(new CilOperand.Entity(P)));
        Assert.False(classifier.OnlyCaches(new CilOperand.Entity(X)));
        Assert.True(classifier.OnlyCaches(new CilOperand.Entity(R)));
        Assert.Throws<ArgumentNullException>(() => classifier.OnlyCaches(null!));
    }

    // `ldsfld F; dup; brtrue L; pop; ldnull; ldftn M; newobj D::.ctor; dup; stsfld F; L: pop; ret`.
    private static CilMethodBody Caches(EntityKey field, int token, params (CilOperation, CilOperand?, int)[] rest) =>
        Body(Method("Caches", token, 0, returns: false),
        [
            Load(field, 0), Row(CilOperation.Duplicate, 1), Row(CilOperation.BranchIfTrue, 2, new CilOperand.BranchTarget(9)), Row(CilOperation.Pop, 1),
            Row(CilOperation.LoadNull, 0), Calls(CilOperation.LoadFunction, Target, 1), Calls(CilOperation.NewObject, DelegateConstructor, 2),
            Row(CilOperation.Duplicate, 1), Row(CilOperation.StoreStaticField, 2, new CilOperand.Entity(field)), Row(CilOperation.Pop, 1),
            Row(CilOperation.Return, 0), .. rest,
        ]);

    // `ldnull; ldftn M; newobj D::.ctor; dup; stsfld F; pop; ret`.
    private static CilMethodBody Stores(EntityKey field, MethodInstanceModel method, int token = 61) =>
        Body(Method("Stores", token, 0, returns: false),
            Row(CilOperation.LoadNull, 0), Calls(CilOperation.LoadFunction, method, 1), Calls(CilOperation.NewObject, DelegateConstructor, 2),
            Row(CilOperation.Duplicate, 1), Row(CilOperation.StoreStaticField, 2, new CilOperand.Entity(field)), Row(CilOperation.Pop, 1),
            Row(CilOperation.Return, 0));

    private static (CilOperation, CilOperand?, int) Load(EntityKey field, int height) =>
        Row(CilOperation.LoadStaticField, height, new CilOperand.Entity(field));

    // The program's types, each method's body by its definition, and the methods whose bodies cannot be read.
    private sealed class Program : ICalleeMethodBodyReader
    {
        private readonly Dictionary<EntityKey, List<MethodDefinitionModel>> _methods = [];
        private readonly Dictionary<EntityKey, CilMethodBody> _bodies = [];

        internal int Reads { get; private set; }

        internal Accessors Exposures { get; } = new();

        internal IEnumerable<MethodDefinitionModel> AllMethods => _methods.Values.SelectMany(static methods => methods);

        internal void In(EntityKey type, params CilMethodBody[] bodies)
        {
            foreach (var body in bodies)
            {
                Of(type).Add(body.Method);
                _bodies[body.Method.Key] = body;
            }
        }

        internal void Unreadable(EntityKey type, MethodInstanceModel method) => Of(type).Add(method.Definition);

        internal List<MethodDefinitionModel> Of(EntityKey type) =>
            _methods.TryGetValue(type, out var methods) ? methods : _methods[type] = [];

        internal CachedDelegateFieldClassifier Classifier() => new(Nests());

        internal CachedDelegateNestReader Nests()
        {
            var types = new TypeTable(this);
            return new(new FieldTable(), types, new MethodTable(this), new NestedTypeResolver(types.All), Exposures, this, Resolver.Instance, new NonFallthroughEntryFinder(), new CachedDelegateWindowFinder());
        }

        public bool TryReadMethodBody(MethodDefinitionModel method, [NotNullWhen(true)] out CilMethodBody? body)
        {
            Reads++;
            return _bodies.TryGetValue(method.Key, out body);
        }

        public bool TryReadMethodBody(MethodInstanceModel method, [NotNullWhen(true)] out CilMethodBody? body) =>
            throw new NotSupportedException();
    }

    private sealed class TypeTable(Program program) : ITypeRepository
    {
        internal IEnumerable<TypeDefinitionModel> All => new[] { Outer, Cache, Deep, Open, Exposed, Inner }.Select(GetTypeDefinition);

        public TypeDefinitionModel GetTypeDefinition(EntityKey key) =>
            new(key, "Fixture", key.ToString(), false, [], [.. program.Of(key).Select(static method => method.Key)])
            {
                Attributes = key == Outer || key == Exposed ? Public : key == Inner ? NestedPublic : NestedPrivate,
                DeclaringType = key == Cache || key == Open ? Outer : key == Deep || key == Inner ? Cache : null,
                GenericArity = key == Open ? 1 : 0,
            };
    }

    private sealed class MethodTable(Program program) : IMethodRepository
    {
        public MethodDefinitionModel GetMethod(EntityKey key) => program.AllMethods.First(method => method.Key == key);
    }

    private sealed class FieldTable : IFieldRepository
    {
        public FieldDefinitionModel GetField(EntityKey key) =>
            new(key, key == F ? Cache : key == Q ? Open : key == I ? Outer : key == G ? Inner : key == C ? Cache : Exposed, key.ToString(), CliValueKind.ManagedReference,
                IsStatic: key != I && key != C)
            {
                IsPrivate = key == R || key == X,
            };
    }

    // Exposes X, and records each field it was asked about.
    internal sealed class Accessors : IUnsafeAccessorFieldExposure
    {
        internal List<EntityKey> Asked { get; } = [];

        public bool Exposes(FieldInstanceModel field)
        {
            Asked.Add(field.Definition.Key);
            return field.Definition.Key == X;
        }
    }
}
