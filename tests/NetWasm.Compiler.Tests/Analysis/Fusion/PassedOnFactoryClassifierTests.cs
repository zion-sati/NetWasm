// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;
using NetWasm.Compiler.Analysis.Fusion;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Tests.Analysis.Allocations.ObjectReplacement;

namespace NetWasm.Compiler.Tests.Analysis.Fusion;

using static ObjectReplacementFixtures;

public sealed class PassedOnFactoryClassifierTests
{
    private static readonly MethodInstanceModel Make = Returning(CliValueKind.ManagedReference);
    // A delegate's: its code is not CIL, so the object cannot be taken apart.
    private static readonly MethodInstanceModel Kept = Constructor(4);
    private static readonly IFilledObjectFinder Filled = new DelegateObjectFinder(new FilledObjectFinder());
    private readonly Parts _parts = new();

    private static MethodInstanceModel Returning(CliValueKind kind)
    {
        var method = Method(2, "Make", isStatic: true, Pair);
        var signature = method.Signature with { ReturnType = kind };
        return method with { Signature = signature, Definition = method.Definition with { Signature = signature } };
    }

    private static CilBuilder Object(CilBuilder code) => code.Op(CilOperation.NewObject, new CilOperand.MethodInstance(Constructor(1)));

    private bool Makes(CilBuilder code, MethodInstanceModel? method = null)
    {
        _parts.Body = Body(code);
        return new PassedOnFactoryClassifier(_parts, _parts, _parts, Filled, _parts).Makes(method ?? Make);
    }

    [Fact]
    public void AMethodThatReturnsItsNewObjectMakesIt()
    {
        Assert.True(Makes(Object(new()).Return()));
        Assert.True(Makes(Object(new()).Op(CilOperation.Nop).Return()));
    }

    // An iterator's method: new Items(-2) { This = this, Count = count }.
    [Fact]
    public void TheObjectMayKeepArgumentsFirst()
    {
        Assert.True(Makes(Keeping(Object(new()), CilOperation.LoadArgument).Return()));
        Assert.True(Makes(Keeping(Keeping(Object(new()), CilOperation.LoadArgument), CilOperation.LoadArgument).Return()));
        Assert.False(Makes(Keeping(new CilBuilder().Op(CilOperation.LoadNull), CilOperation.LoadArgument).Return()));
        Assert.True(Makes(Keeping(Object(new()), CilOperation.LoadLocal).Return()));
        Assert.False(Makes(Object(new()).Local(CilOperation.LoadArgument, 0).Access(CilOperation.StoreField, First).Op(CilOperation.LoadNull)
            .Local(CilOperation.LoadArgument, 0).Access(CilOperation.StoreField, First).Return()));

        static CilBuilder Keeping(CilBuilder code, CilOperation load) =>
            code.Op(CilOperation.Duplicate).Local(load, 0).Access(CilOperation.StoreField, First);
    }

    // List's IEnumerable<T>.GetEnumerator returns its struct enumerator.
    [Fact]
    public void AStructInABoxIsAnObjectOfItsOwn()
    {
        Assert.True(Makes(new CilBuilder().Local(CilOperation.LoadLocal, 0).Op(CilOperation.Box, new CilOperand.TypeIdentity(Point)).Return()));
        _parts.Replaceable = false;
        Assert.False(Makes(new CilBuilder().Local(CilOperation.LoadLocal, 0).Op(CilOperation.Box, new CilOperand.TypeIdentity(Point)).Return()));
    }

    // A lambda that captures: new Func<int, bool>(new Captured { Limit = limit }.Test).
    [Fact]
    public void TheObjectMayBeWhatAReturnedDelegateIsOver()
    {
        Assert.True(Makes(Delegate(Object(new())).Return()));
        Assert.True(Makes(Delegate(Object(new()).Op(CilOperation.Duplicate).Local(CilOperation.LoadArgument, 0).Access(CilOperation.StoreField, First))
            .Return()));
        Assert.False(Makes(Delegate(new CilBuilder().Op(CilOperation.LoadNull)).Return()));
        Assert.False(Makes(Delegate(new CilBuilder().Local(CilOperation.LoadArgument, 0)).Return()));

        static CilBuilder Delegate(CilBuilder code) => code
            .Op(CilOperation.LoadFunction, new CilOperand.MethodInstance(Method(3, "Test", isStatic: false, Pair)))
            .Op(CilOperation.NewObject, new CilOperand.MethodInstance(Kept));
    }

    // Which path a call takes is known only in its caller.
    [Fact]
    public void OnePathThatMakesOneIsEnough() =>
        Assert.True(Makes(new CilBuilder().Local(CilOperation.LoadArgument, 0).Branch(CilOperation.BranchIfTrue, "own")
            .Op(CilOperation.LoadNull).Return().Label("own").Op(CilOperation.NewObject, new CilOperand.MethodInstance(Constructor(1))).Return()));

    [Fact]
    public void AnObjectThatIsNotTheOneReturnedDoesNotCount()
    {
        Assert.False(Makes(Object(new()).Op(CilOperation.Pop).Op(CilOperation.LoadNull).Return()));
        Assert.False(Makes(new CilBuilder().Op(CilOperation.LoadNull).Return()));
    }

    [Fact]
    public void AnObjectThatCannotBeTakenApartDoesNotCount()
    {
        _parts.Replaceable = false;

        Assert.False(Makes(Object(new()).Return()));
    }

    // The specialized body is the one a caller gets.
    [Fact]
    public void TheSpecializedBodyIsRead()
    {
        _parts.Specialized = Body(new CilBuilder().Op(CilOperation.LoadNull).Return());

        Assert.False(Makes(Object(new()).Return()));
    }

    [Fact]
    public void OnlyAMethodWithABodyThatReturnsAnObjectIsRead()
    {
        Assert.False(Makes(Object(new()).Return(), Returning(CliValueKind.I4)));
        Assert.False(Makes(Object(new()).Return(), Make with { Definition = Make.Definition with { RelativeVirtualAddress = 0 } }));
        Assert.Equal(0, _parts.Reads);
        _parts.Body = null;
        Assert.False(new PassedOnFactoryClassifier(_parts, _parts, _parts, Filled, _parts).Makes(Make));
    }

    [Fact]
    public void EachMethodIsReadOnce()
    {
        _parts.Body = Body(Object(new()).Return());
        var classifier = new PassedOnFactoryClassifier(_parts, _parts, _parts, Filled, _parts);

        Assert.True(classifier.Makes(Make));
        Assert.True(classifier.Makes(Make));
        Assert.Equal(1, _parts.Reads);
    }

    // LINQ's Skip: checks its arguments, may return an empty array, and else what another method makes.
    [Fact]
    public void AMethodThatReturnsWhatAnotherMakesMakesIt()
    {
        var (outer, inner, empty) = (Named(10), Named(11), Named(12));
        _parts.Bodies[outer.CanonicalName] = Body(new CilBuilder().Local(CilOperation.LoadArgument, 0).Branch(CilOperation.BranchIfTrue, "own")
            .Op(CilOperation.Call, new CilOperand.MethodInstance(empty)).Return()
            .Label("own").Op(CilOperation.Call, new CilOperand.MethodInstance(inner)).Return());
        _parts.Bodies[inner.CanonicalName] = Body(Object(new()).Return());
        _parts.Bodies[empty.CanonicalName] = Body(new CilBuilder().Op(CilOperation.LoadNull).Return());

        var classifier = Classifier();

        Assert.True(classifier.Makes(outer));
        Assert.False(classifier.Makes(empty));
    }

    // `list is IList<T> known ? new A(known) : new B(list)`, of which either may be the one.
    [Theory]
    [InlineData(true, false, true)]
    [InlineData(false, true, true)]
    [InlineData(false, false, false)]
    public void TheObjectMayComeFromALocal(bool first, bool second, bool makes)
    {
        var code = Value(new CilBuilder().Local(CilOperation.LoadArgument, 0).Branch(CilOperation.BranchIfTrue, "second"), first)
            .Local(CilOperation.StoreLocal, 1).Branch(CilOperation.Branch, "end");
        code = Value(code.Label("second"), second).Local(CilOperation.StoreLocal, 1);
        // Another local's object is not the one returned.
        code = Object(code).Local(CilOperation.StoreLocal, 2);

        Assert.Equal(makes, Makes(code.Label("end").Local(CilOperation.LoadLocal, 1).Return()));

        static CilBuilder Value(CilBuilder code, bool isNew) => isNew ? Object(code) : code.Op(CilOperation.LoadNull);
    }

    // The result of a call that may go to another method, or that is not what is returned, says nothing.
    [Theory]
    [InlineData("called directly", true)]
    [InlineData("called on an object", true)]
    [InlineData("a virtual method", false)]
    [InlineData("a method of a struct called on a box", false)]
    [InlineData("dropped", false)]
    [InlineData("kept with an argument", false)]
    [InlineData("no method known", false)]
    [InlineData("returns a number", false)]
    [InlineData("has no body", false)]
    public void OnlyTheResultOfADirectCallCounts(string how, bool makes)
    {
        var inner = Named(11);
        inner = how switch
        {
            "a virtual method" => inner with { Definition = inner.Definition with { IsVirtual = true } },
            "a method of a struct called on a box" => inner with { DeclaringType = Point },
            "returns a number" => inner with { Signature = inner.Signature with { ReturnType = CliValueKind.I4 } },
            "has no body" => inner with { Definition = inner.Definition with { RelativeVirtualAddress = 0 } },
            _ => inner,
        };
        _parts.Bodies[inner.CanonicalName] = Body(Object(new()).Return());
        _parts.Unknown = how == "no method known";
        var code = new CilBuilder().Op(how is "called on an object" or "a virtual method" or "a method of a struct called on a box"
            ? CilOperation.CallVirtual : CilOperation.Call, new CilOperand.MethodInstance(inner));
        if (how == "dropped") code.Op(CilOperation.Pop).Op(CilOperation.LoadNull);
        if (how == "kept with an argument") code.Op(CilOperation.Duplicate).Local(CilOperation.LoadArgument, 0).Access(CilOperation.StoreField, First);
        _parts.Bodies[Named(10).CanonicalName] = Body(code.Return());

        Assert.Equal(makes, Classifier().Makes(Named(10)));
    }

    // Three methods return each other's results in a ring; the answer is one for all, whichever is asked first.
    [Theory]
    [InlineData(0, true)]
    [InlineData(1, true)]
    [InlineData(2, true)]
    [InlineData(0, false)]
    [InlineData(1, false)]
    [InlineData(2, false)]
    public void MethodsThatReturnEachOthersResultsHaveOneAnswer(int asked, bool makes)
    {
        MethodInstanceModel[] ring = [Named(10), Named(11), Named(12)];
        for (var index = 0; index < ring.Length; index++)
        {
            var code = new CilBuilder().Local(CilOperation.LoadArgument, 0).Branch(CilOperation.BranchIfTrue, "next");
            code = index == 2 && makes ? Object(code) : code.Op(CilOperation.LoadNull);
            _parts.Bodies[ring[index].CanonicalName] = Body(code.Return()
                .Label("next").Op(CilOperation.Call, new CilOperand.MethodInstance(ring[(index + 1) % 3])).Return());
        }

        var classifier = Classifier();
        classifier.Makes(ring[asked]);

        Assert.All(ring, method => Assert.Equal(makes, classifier.Makes(method)));
        Assert.Equal(3, _parts.Reads);
    }

    // The search ends at the first method that makes an object, with no answer yet for one whose callees it did not reach.
    [Fact]
    public void AMethodTheSearchDidNotFinishIsAskedAbout()
    {
        MethodInstanceModel[] methods = [Named(10), Named(11), Named(12), Named(13)];
        CilBuilder Calls(params int[] callees)
        {
            var code = new CilBuilder();
            foreach (var callee in callees)
            {
                code = code.Local(CilOperation.LoadArgument, 0).Branch(CilOperation.BranchIfTrue, "not" + callee)
                    .Op(CilOperation.Call, new CilOperand.MethodInstance(methods[callee])).Return().Label("not" + callee);
            }
            return code;
        }
        _parts.Bodies[methods[0].CanonicalName] = Body(Calls(1, 2).Op(CilOperation.LoadNull).Return());
        _parts.Bodies[methods[1].CanonicalName] = Body(Calls(3).Op(CilOperation.LoadNull).Return());
        _parts.Bodies[methods[2].CanonicalName] = Body(Object(new()).Return());
        _parts.Bodies[methods[3].CanonicalName] = Body(Object(new()).Return());

        var classifier = Classifier();

        Assert.True(classifier.Makes(methods[0]));
        Assert.True(classifier.Makes(methods[1]));
    }

    // A body that returns neither a new object nor a call's result is not worth its rules.
    [Fact]
    public void ABodyThatCanMakeNoneIsNotSpecialized()
    {
        _parts.Specialized = Body(Object(new()).Return());

        Assert.False(Makes(new CilBuilder().Op(CilOperation.LoadNull).Return()));
    }

    private PassedOnFactoryClassifier Classifier() => new(_parts, _parts, _parts, Filled, _parts);

    private static MethodInstanceModel Named(int token)
    {
        var method = Method(token, "Make" + token, isStatic: true, Pair);
        var signature = method.Signature with { ReturnType = CliValueKind.ManagedReference };
        return method with { Signature = signature, Definition = method.Definition with { Signature = signature } };
    }

    [Fact]
    public void EveryArgumentIsRequired()
    {
        Assert.Throws<ArgumentNullException>(() => new PassedOnFactoryClassifier(null!, _parts, _parts, Filled, _parts));
        Assert.Throws<ArgumentNullException>(() => new PassedOnFactoryClassifier(_parts, null!, _parts, Filled, _parts));
        Assert.Throws<ArgumentNullException>(() => new PassedOnFactoryClassifier(_parts, _parts, null!, Filled, _parts));
        Assert.Throws<ArgumentNullException>(() => new PassedOnFactoryClassifier(_parts, _parts, _parts, null!, _parts));
        Assert.Throws<ArgumentNullException>(() => new PassedOnFactoryClassifier(_parts, _parts, _parts, Filled, null!));
        Assert.Throws<ArgumentNullException>(() => new PassedOnFactoryClassifier(_parts, _parts, _parts, Filled, _parts).Makes(null!));
    }

    private sealed class Parts : ICalleeMethodBodyReader, IMethodSpecializer, IReplaceableObjectTypeReader, ICalledMethodResolver
    {
        public CilMethodBody? Body { get; set; }

        // The bodies of methods other than the one asked about.
        public Dictionary<string, CilMethodBody> Bodies { get; } = [];

        public bool Unknown { get; set; }

        public MethodInstanceModel? Resolve(CilInstruction instruction) =>
            Unknown ? null : ((CilOperand.MethodInstance)instruction.Operand).Value;

        public CilMethodBody? Specialized { get; set; }

        public bool Replaceable { get; set; } = true;

        public int Reads { get; private set; }

        public bool TryReadMethodBody(MethodDefinitionModel method, [NotNullWhen(true)] out CilMethodBody? body) =>
            throw new NotSupportedException();

        public bool TryReadMethodBody(MethodInstanceModel method, [NotNullWhen(true)] out CilMethodBody? body)
        {
            Reads++;
            return (body = Bodies.GetValueOrDefault(method.CanonicalName) ?? Body) is not null;
        }

        public CilMethodBody Rewrite(CilMethodBody body) => Specialized ?? body;

        public CliTypeIdentity? Read(CilInstruction instruction) => instruction switch
        {
            { Operation: CilOperation.NewObject, Operand: CilOperand.MethodInstance { Value: var constructor } } when Replaceable && !ReferenceEquals(constructor, Kept) => Pair,
            { Operation: CilOperation.Box, Operand: CilOperand.TypeIdentity { Value: var type } } when Replaceable => type,
            _ => null,
        };
    }
}
