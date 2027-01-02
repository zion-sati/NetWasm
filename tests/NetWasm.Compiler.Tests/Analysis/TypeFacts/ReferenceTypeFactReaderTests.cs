// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.TypeFacts;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.KnownArguments.KnownArgumentTestKit;
using static NetWasm.Compiler.Tests.Analysis.TypeFacts.TypeFactTestKit;

namespace NetWasm.Compiler.Tests.Analysis.TypeFacts;

// The value read is the one on top of the stack at the row given.
public sealed class ReferenceTypeFactReaderTests
{
    [Fact]
    public void AnObjectTheBodyCreatesHasItsClass() =>
        Assert.Equal(new TypeFact(Square, true), Read(1, [], New(0), Row(CilOperation.Pop, 1)));

    [Fact]
    public void AnyOtherValueHasItsStaticType()
    {
        Assert.Equal(new TypeFact(Shape, false), Read(1, [(1, Shape)], Argument(0, 0), Row(CilOperation.Pop, 1)));
        Assert.Equal(new TypeFact(Circle, true), Read(1, [(1, Circle)], Argument(0, 0), Row(CilOperation.Pop, 1)));
        Assert.Null(Read(1, [], Argument(0, 0), Row(CilOperation.Pop, 1)));
        Assert.Null(Read(1, [(1, Point)], Argument(0, 0), Row(CilOperation.Pop, 1)));
        Assert.Null(Read(1, [(1, CliTypeIdentity.UnmanagedPointer(Point))], Argument(0, 0), Row(CilOperation.Pop, 1)));
        Assert.Null(Read(1, [(1, CliTypeIdentity.GenericParameter(method: false, 0))], Argument(0, 0), Row(CilOperation.Pop, 1)));
    }

    [Fact]
    public void ACopyIsWhatItCopies()
    {
        Assert.Equal(new TypeFact(Square, true), Read(2, [], New(0), Row(CilOperation.Duplicate, 1), Row(CilOperation.Pop, 2), Row(CilOperation.Pop, 1)));
        Assert.Equal(new TypeFact(Square, true), Read(3, [(3, Shape)],
            New(0), Local(CilOperation.StoreLocal, 0, 1), Local(CilOperation.LoadLocal, 0, 0), Row(CilOperation.Pop, 1)));
    }

    // Local 1 copies local 0, which holds an argument typed Animal; both are typed IShape. The second read takes the
    // fact the first one found.
    [Fact]
    public void ALocalTellsWhatItsStoredValueWas()
    {
        var animal = Class("Animal");
        var body = Facts([(1, animal), (3, Shape), (5, Shape), (7, Shape)],
            Argument(0, 0), Local(CilOperation.StoreLocal, 0, 1),
            Local(CilOperation.LoadLocal, 0, 0), Local(CilOperation.StoreLocal, 1, 1),
            Local(CilOperation.LoadLocal, 1, 0), Row(CilOperation.Pop, 1),
            Local(CilOperation.LoadLocal, 0, 0), Row(CilOperation.Pop, 1));

        Assert.Equal(new TypeFact(animal, false), Reader().Read(body, 5));
        Assert.Equal(new TypeFact(animal, false), body.StoredFacts[1]);
        Assert.Equal(new TypeFact(animal, false), Reader().Read(body, 7));
    }

    [Fact]
    public void ALocalWhoseStoredValueIsUnknownHasItsOwnType() => Assert.Equal(new TypeFact(Shape, false), Read(3, [(3, Shape)],
        Argument(0, 0), Local(CilOperation.StoreLocal, 0, 1), Local(CilOperation.LoadLocal, 0, 0), Row(CilOperation.Pop, 1)));

    [Fact]
    public void ALocalStoredTwiceHasItsOwnType() => Assert.Equal(new TypeFact(Shape, false), Read(5, [(5, Shape)],
        New(0), Local(CilOperation.StoreLocal, 0, 1), New(0), Local(CilOperation.StoreLocal, 0, 1),
        Local(CilOperation.LoadLocal, 0, 0), Row(CilOperation.Pop, 1)));

    [Fact]
    public void ALocalStoredFromItselfEndsTheWalk() => Assert.Equal(new TypeFact(Shape, false), Read(3, [(1, Shape), (3, Shape)],
        Local(CilOperation.LoadLocal, 0, 0), Local(CilOperation.StoreLocal, 0, 1), Local(CilOperation.LoadLocal, 0, 0), Row(CilOperation.Pop, 1)));

    // The two arms push different objects of one static type.
    [Fact]
    public void AValuePathsJoinHasItsStaticType() => Assert.Equal(new TypeFact(Shape, false), Read(5, [(5, Shape)],
        Argument(0, 0), Row(CilOperation.BranchIfTrue, 1, new CilOperand.BranchTarget(4)),
        New(0), Row(CilOperation.Branch, 1, new CilOperand.BranchTarget(5)),
        New(0), Row(CilOperation.Pop, 1)));

    // A call's first argument lies below its second: its own copies are followed, and a stack that is not so deep has none.
    [Fact]
    public void AValueBelowTheTopIsRead()
    {
        var body = Facts([], New(0), Row(CilOperation.Duplicate, 1), Argument(0, 2), Row(CilOperation.Pop, 3), Row(CilOperation.Pop, 2),
            Row(CilOperation.Pop, 1));
        body = body with
        {
            StaticTypes = ImmutableDictionary<int, ImmutableArray<CliTypeIdentity?>>.Empty.Add(3, [Shape, Shape, Class("Animal")]),
        };

        Assert.Equal(new TypeFact(Class("Animal"), false), Reader().Read(body, 3, 0));
        Assert.Equal(new TypeFact(Square, true), Reader().Read(body, 3, 1));
        Assert.Equal(new TypeFact(Square, true), Reader().Read(body, 3, 2));
    }

    [Fact]
    public void CodeNoPathReachesHasNoFact()
    {
        var body = Facts([(1, Shape)], New(0), Row(CilOperation.Pop, 1));
        var stacks = body.Validated with { InstructionEntryStacks = ImmutableDictionary<int, ImmutableArray<CliValueKind>>.Empty };

        Assert.Null(Reader().Read(body with { Validated = stacks }, 1));
    }

    // Argument 0 is one the copy knows the class of; of argument 1 its declared type is all there is.
    [Fact]
    public void AnArgumentHasTheClassItsCopyKnows()
    {
        var known = new Dictionary<int, CliTypeIdentity> { [0] = Square };

        Assert.Equal(new TypeFact(Square, IsExact: true), Read(0));
        Assert.Equal(new TypeFact(Shape, IsExact: false), Read(1));

        TypeFact? Read(int argument) => Reader().Read(
            Facts([(1, Shape)], Argument(argument, 0), Row(CilOperation.Pop, 1)) with { ArgumentTypes = known }, 1);
    }

    [Fact]
    public void ItsServicesAndBodyAreRequired()
    {
        Assert.Throws<ArgumentNullException>(() => new ReferenceTypeFactReader(null!, new Sole()));
        Assert.Throws<ArgumentNullException>(() => new ReferenceTypeFactReader(new Created(), null!));
        Assert.Throws<ArgumentNullException>(() => Reader().Read(null!, 0));
    }

    private static (CilOperation, CilOperand?, int) New(int height) => Row(CilOperation.NewObject, height, new CilOperand.TypeIdentity(Square));

    private static (CilOperation, CilOperand?, int) Local(CilOperation operation, int local, int height) =>
        Row(operation, height, new CilOperand.Index(local));

    private static ReferenceTypeFactReader Reader() => new(new Created(), new Sole());

    private static TypeFact? Read(int consumer, (int Row, CliTypeIdentity Type)[] types, params (CilOperation, CilOperand?, int)[] rows) =>
        Reader().Read(Facts(types, rows), consumer);

    private static TypeFactBody Facts((int Row, CliTypeIdentity Type)[] types, params (CilOperation, CilOperand?, int)[] rows)
    {
        var body = Body(Method("M", 1, 1), [.. rows, Row(CilOperation.Return, 0)]);
        var (validated, origins) = Analyze(body);
        return new(body, validated, origins,
            types.ToImmutableDictionary(static type => type.Row, static type => ImmutableArray.Create<CliTypeIdentity?>(type.Type)),
            new SoleStoreFinder().Find(validated, origins), new Dictionary<int, CliTypeIdentity>());
    }

    // A newobj row makes the type it names, and Circle has no subclass.
    private sealed class Created : ICreatedTypeReader
    {
        public CliTypeIdentity? Read(CilMethodBody body, CilInstruction instruction) =>
            instruction is { Operation: CilOperation.NewObject, Operand: CilOperand.TypeIdentity { Value: var type } } ? type : null;
    }

    private sealed class Sole : ISoleRuntimeTypeClassifier
    {
        public bool IsSole(CliTypeIdentity type) => type == Circle;
    }
}
