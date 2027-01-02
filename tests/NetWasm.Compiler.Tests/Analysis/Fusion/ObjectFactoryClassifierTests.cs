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

public sealed class ObjectFactoryClassifierTests
{
    private static readonly MethodInstanceModel Make = Returning(CliValueKind.ManagedReference);
    // A delegate's: its code is not CIL, so the object cannot be taken apart.
    private static readonly MethodInstanceModel Kept = Constructor(4);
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
        return new ObjectFactoryClassifier(_parts, _parts, _parts, new DelegateObjectFinder(new FilledObjectFinder())).Makes(method ?? Make);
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
        Assert.False(new ObjectFactoryClassifier(_parts, _parts, _parts, new DelegateObjectFinder(new FilledObjectFinder())).Makes(Make));
    }

    [Fact]
    public void EachMethodIsReadOnce()
    {
        _parts.Body = Body(Object(new()).Return());
        var classifier = new ObjectFactoryClassifier(_parts, _parts, _parts, new DelegateObjectFinder(new FilledObjectFinder()));

        Assert.True(classifier.Makes(Make));
        Assert.True(classifier.Makes(Make));
        Assert.Equal(1, _parts.Reads);
    }

    [Fact]
    public void EveryArgumentIsRequired()
    {
        Assert.Throws<ArgumentNullException>(() => new ObjectFactoryClassifier(null!, _parts, _parts, new DelegateObjectFinder(new FilledObjectFinder())));
        Assert.Throws<ArgumentNullException>(() => new ObjectFactoryClassifier(_parts, null!, _parts, new DelegateObjectFinder(new FilledObjectFinder())));
        Assert.Throws<ArgumentNullException>(() => new ObjectFactoryClassifier(_parts, _parts, null!, new DelegateObjectFinder(new FilledObjectFinder())));
        Assert.Throws<ArgumentNullException>(() => new ObjectFactoryClassifier(_parts, _parts, _parts, null!));
        Assert.Throws<ArgumentNullException>(() => new ObjectFactoryClassifier(_parts, _parts, _parts, new DelegateObjectFinder(new FilledObjectFinder())).Makes(null!));
    }

    private sealed class Parts : ICalleeMethodBodyReader, IMethodSpecializer, IReplaceableObjectTypeReader
    {
        public CilMethodBody? Body { get; set; }

        public CilMethodBody? Specialized { get; set; }

        public bool Replaceable { get; set; } = true;

        public int Reads { get; private set; }

        public bool TryReadMethodBody(MethodDefinitionModel method, [NotNullWhen(true)] out CilMethodBody? body) =>
            throw new NotSupportedException();

        public bool TryReadMethodBody(MethodInstanceModel method, [NotNullWhen(true)] out CilMethodBody? body)
        {
            Reads++;
            return (body = Body) is not null;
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
