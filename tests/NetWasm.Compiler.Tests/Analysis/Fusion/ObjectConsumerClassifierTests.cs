// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;
using NetWasm.Compiler.Analysis.Fusion;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Tests.Analysis.Allocations.ObjectReplacement;

namespace NetWasm.Compiler.Tests.Analysis.Fusion;

using static ObjectReplacementFixtures;

public sealed class ObjectConsumerClassifierTests
{
    private const CliValueKind Reference = CliValueKind.ManagedReference;
    private static readonly MethodInstanceModel Next = Method(1, "Next", isStatic: false, Pair, Pair);
    private static readonly MethodInstanceModel Override = Method(2, "Override", isStatic: false, Pair, Pair);
    private readonly Parts _parts = new();
    private readonly ObjectConsumerClassifier _classifier;

    public ObjectConsumerClassifierTests() => _classifier = new(new OperandMethodResolver(), _parts, _parts, new InstanceFieldReader(), _parts);

    private static MethodInstanceModel Virtual(MethodInstanceModel method) =>
        method with { Definition = method.Definition with { IsVirtual = true } };

    private static CilBuilder This() => new CilBuilder().Local(CilOperation.LoadArgument, 0);

    // What the instruction after the load, or the one given, does with the object, with the objects given on its stack.
    private ObjectArgumentUse? Classify(CilBuilder code, int consumer = 1, int load = 0, int depth = 1) =>
        _classifier.Classify(Facts(Body(code.Return()),
            [.. Enumerable.Range(1, consumer).Select(index =>
                (index, Enumerable.Repeat(Reference, Math.Min(index, depth)).ToArray()))]), load, consumer, Pair);

    [Fact]
    public void AFieldReadIsAFieldUse() =>
        Assert.Equal(new(ObjectArgumentUseKind.Field, 0), Classify(This().Access(CilOperation.LoadField, First)));

    // Stored into another object's field, it escapes.
    [Fact]
    public void AStoreIsAFieldUseOfTheObjectItWritesToOnly()
    {
        CilBuilder Code() => This().Local(CilOperation.LoadArgument, 1).Access(CilOperation.StoreField, First);

        Assert.Equal(new(ObjectArgumentUseKind.Field, 0), Classify(Code(), consumer: 2, load: 0, depth: 2));
        Assert.Null(Classify(Code(), consumer: 2, load: 1, depth: 2));
    }

    [Fact]
    public void AFieldsAddressIsAFieldUseWhereNothingKeepsIt()
    {
        CilBuilder Code() => This().Access(CilOperation.LoadFieldAddress, First).Op(CilOperation.Pop);
        _parts.End = 2;

        Assert.Equal(new(ObjectArgumentUseKind.Field, 0), Classify(Code()));
        Assert.Equal((1, Int32), _parts.Asked);

        _parts.End = null;
        Assert.Null(Classify(Code()));
    }

    // A volatile access is not one the replacer takes.
    [Fact]
    public void APrefixedAccessIsUnknown() =>
        Assert.Null(Classify(This().Op(CilOperation.Volatile).Access(CilOperation.LoadField, First), consumer: 2));

    [Theory]
    [InlineData(CilOperation.BranchIfTrue)]
    [InlineData(CilOperation.BranchIfFalse)]
    public void ANullTestLooksAtTheObject(CilOperation branch) =>
        Assert.Equal(new(ObjectArgumentUseKind.Looked, 0), Classify(This().Branch(branch, "end").Label("end")));

    [Fact]
    public void ADropLooksAtTheObjectAndAReturnGivesItBack()
    {
        Assert.Equal(new(ObjectArgumentUseKind.Looked, 0), Classify(This().Op(CilOperation.Pop)));
        Assert.Equal(new(ObjectArgumentUseKind.Returned, 0), Classify(This()));
    }

    [Theory]
    [InlineData(CilOperation.CompareEqual)]
    [InlineData(CilOperation.StoreLocal)]
    [InlineData(CilOperation.StoreStaticField)]
    [InlineData(CilOperation.Throw)]
    [InlineData(CilOperation.CastClass)]
    public void AnythingElseIsUnknown(CilOperation operation) => Assert.Null(Classify(This().Op(operation)));

    // Code after a throw or a call that never returns has no stack, so which operand the object is cannot be told.
    [Fact]
    public void AUseNoPathReachesIsUnknown()
    {
        var method = Facts(Body(This().Op(CilOperation.Pop).Return())) with { EntryStacks = new Dictionary<int, ImmutableArray<CliValueKind>>() };

        Assert.Null(_classifier.Classify(method, 0, 1, Pair));
    }

    // Which argument the object is, whatever the call's kind.
    [Theory]
    [InlineData(CilOperation.Call)]
    [InlineData(CilOperation.CallVirtual)]
    public void ACallPassesTheObjectAsTheArgumentItIs(CilOperation operation)
    {
        CilBuilder Code() => This().Local(CilOperation.LoadArgument, 1).Op(operation, new CilOperand.MethodInstance(Next));

        Assert.Equal(new(ObjectArgumentUseKind.Passed, 0, new(2, Next, 0)), Classify(Code(), consumer: 2, load: 0, depth: 2));
        // The receiver is another object, which a callvirt checks for null.
        Assert.Equal(new(ObjectArgumentUseKind.Passed, 1, new(2, Next, 1) { ChecksReceiver = operation == CilOperation.CallVirtual }),
            Classify(Code(), consumer: 2, load: 1, depth: 2));
    }

    [Fact]
    public void AVirtualCallOnTheObjectReachesItsTypesMethod()
    {
        CilBuilder Code() => This().Local(CilOperation.LoadArgument, 1)
            .Op(CilOperation.CallVirtual, new CilOperand.MethodInstance(Virtual(Next)));
        _parts.Target = Override;

        Assert.Equal(new(ObjectArgumentUseKind.Passed, 0, new(2, Override, 0)), Classify(Code(), consumer: 2, load: 0, depth: 2));
        Assert.Equal(Pair, _parts.Receiver);
        // Another object's type picks the method the object is passed to.
        Assert.Null(Classify(Code(), consumer: 2, load: 1, depth: 2));

        _parts.Target = null;
        Assert.Null(Classify(Code(), consumer: 2, load: 0, depth: 2));
    }

    // A base call reaches the method it names.
    [Fact]
    public void ACallToAVirtualMethodReachesTheMethodItNames()
    {
        var named = Virtual(Next);
        _parts.Target = Override;

        Assert.Equal(new(ObjectArgumentUseKind.Passed, 0, new(2, named, 0)), Classify(This().Local(CilOperation.LoadArgument, 1)
            .Op(CilOperation.Call, new CilOperand.MethodInstance(named)), consumer: 2, load: 0, depth: 2));
    }

    [Fact]
    public void ACallThatReachesNoKnownBodyIsUnknown()
    {
        var bodiless = Next with { Definition = Next.Definition with { RelativeVirtualAddress = 0 } };

        Assert.Null(Classify(This().Local(CilOperation.LoadArgument, 1).Op(CilOperation.Call, new CilOperand.MethodInstance(bodiless)),
            consumer: 2, load: 0, depth: 2));
        Assert.Null(Classify(This().Op(CilOperation.Call)));
    }

    // The delegate is called where it is the receiver; as an argument of a delegate's call it goes on to a method unknown.
    [Fact]
    public void ACallOfADelegateInvokesIt()
    {
        CilBuilder Code() => This().Local(CilOperation.LoadArgument, 1).Op(CilOperation.CallVirtual, new CilOperand.MethodInstance(Virtual(Next)));
        _parts.Delegate = DelegateMethodKind.Invoke;

        Assert.Equal(new(ObjectArgumentUseKind.Invoked, 0), Classify(Code(), consumer: 2, load: 0, depth: 2));
        Assert.Null(Classify(Code(), consumer: 2, load: 1, depth: 2));

        _parts.Delegate = DelegateMethodKind.Constructor;
        Assert.Null(Classify(Code(), consumer: 2, load: 0, depth: 2));
    }

    // The new object is the constructor's argument 0.
    [Fact]
    public void AConstructionPassesTheObjectToTheConstructor()
    {
        var constructor = Constructor(3, Pair, Pair);
        CilBuilder Code() => This().Local(CilOperation.LoadArgument, 1).Op(CilOperation.NewObject, new CilOperand.MethodInstance(constructor));

        foreach (var argument in new[] { 0, 1 })
        {
            Assert.Equal(new(ObjectArgumentUseKind.Passed, argument, new(2, constructor, argument + 1) { Constructs = true }),
                Classify(Code(), consumer: 2, load: argument, depth: 2));
        }
    }

    // A struct has no object to create first, and a constructor with no body, as a string's, cannot be inlined.
    [Fact]
    public void AConstructionWithNoObjectToCreateFirstIsUnknown()
    {
        var constructor = Constructor(3, Pair);
        ObjectArgumentUse? Constructed(MethodInstanceModel called) => Classify(This().Op(CilOperation.NewObject, new CilOperand.MethodInstance(called)));

        Assert.NotNull(Constructed(constructor));
        Assert.Null(Constructed(constructor with { DeclaringType = Point }));
        Assert.Null(Constructed(constructor with { Definition = constructor.Definition with { RelativeVirtualAddress = 0 } }));
        Assert.Null(Classify(This().Op(CilOperation.NewObject)));
    }

    // The construction takes something else: the object is below its arguments.
    [Fact]
    public void AConstructionThatDoesNotTakeTheObjectIsUnknown() =>
        Assert.Null(Classify(This().Local(CilOperation.LoadArgument, 1).Op(CilOperation.NewObject, new CilOperand.MethodInstance(Constructor(3, Pair))),
            consumer: 2, load: 0, depth: 2));

    // The value the call takes is not the load's.
    [Fact]
    public void ACallThatDoesNotTakeTheObjectIsUnknown()
    {
        var body = Body(This().Op(CilOperation.Pop).Local(CilOperation.LoadArgument, 1).Local(CilOperation.LoadArgument, 1)
            .Op(CilOperation.Call, new CilOperand.MethodInstance(Next)).Return());

        Assert.Null(_classifier.Classify(Facts(body, (1, [Reference]), (3, [Reference]), (4, [Reference, Reference])), 0, 4, Pair));
    }

    [Fact]
    public void EveryArgumentIsRequired()
    {
        var methods = new OperandMethodResolver();
        var fields = new InstanceFieldReader();

        Assert.Throws<ArgumentNullException>(() => new ObjectConsumerClassifier(null!, _parts, _parts, fields, _parts));
        Assert.Throws<ArgumentNullException>(() => new ObjectConsumerClassifier(methods, null!, _parts, fields, _parts));
        Assert.Throws<ArgumentNullException>(() => new ObjectConsumerClassifier(methods, _parts, null!, fields, _parts));
        Assert.Throws<ArgumentNullException>(() => new ObjectConsumerClassifier(methods, _parts, _parts, null!, _parts));
        Assert.Throws<ArgumentNullException>(() => new ObjectConsumerClassifier(methods, _parts, _parts, fields, null!));
        Assert.Throws<ArgumentNullException>(() => _classifier.Classify(null!, 0, 1, Pair));
        Assert.Throws<ArgumentNullException>(() => _classifier.Classify(Facts(Body(new CilBuilder().Return())), 0, 0, null!));
    }

    // One dispatch target, and one answer about a field's address.
    private sealed class Parts : IDispatchTargetResolver, IDelegateMethodClassifier, IFieldAddressUseReader
    {
        public DelegateMethodKind Delegate { get; set; }

        public DelegateMethodKind Classify(MethodInstanceModel method) => Delegate;

        public MethodInstanceModel? Target { get; set; }

        public CliTypeIdentity? Receiver { get; private set; }

        public int? End { get; set; }

        public (int Address, CliTypeIdentity Type) Asked { get; private set; }

        public DispatchTargetModel? Resolve(MethodInstanceModel declaration, CliTypeIdentity receiver)
        {
            Receiver = receiver;
            return Target is { } target ? new(receiver, target) : null;
        }

        public int? Read(ObjectReplacementMethod method, int address, CliTypeIdentity type)
        {
            Asked = (address, type);
            return End;
        }
    }
}
