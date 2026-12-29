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

public sealed class DelegatePassageReaderTests
{
    private static readonly MethodInstanceModel Callee = Method(1, "Count", isStatic: true, Pair, Other);
    private static readonly MethodInstanceModel Creation = Method(2, ".ctor", isStatic: false, Other);
    private readonly Parts _parts = new();
    private readonly DelegatePassageReader _reader;

    public DelegatePassageReaderTests() => _reader = new(new OperandMethodResolver(), _parts, _parts, _parts, _parts);

    // The object, the lambda, and the delegate over them, then the code: the delegate is made at 2.
    private DelegatePassage? Read(CilBuilder code) => _reader.Read(Facts(Body(code.Return())), 0);

    private static CilBuilder Made(MethodInstanceModel? constructor = null, CilOperation creation = CilOperation.NewObject) => new CilBuilder()
        .Load(0).Op(CilOperation.LoadFunction).Op(creation, new CilOperand.MethodInstance(constructor ?? Creation));

    private static CilBuilder Kept() => Made().Local(CilOperation.StoreLocal, 1);

    // The callee is opened, as only there it shows what becomes of the object.
    [Fact]
    public void TheCallsThatTakeTheDelegateFromItsLocalAreRead()
    {
        _parts.Calls.Add(4, new(5, Callee, 0));
        _parts.Calls.Add(6, new(7, Callee, 0) { ChecksReceiver = true });

        var held = Read(Kept().Load(1).Op(CilOperation.Pop).Load(1).Op(CilOperation.Pop))!.Value;

        Assert.Equal(2, held.Creation);
        Assert.Equal([new ObjectCall(5, Callee, 0) { Opens = true }, new ObjectCall(7, Callee, 0) { ChecksReceiver = true, Opens = true }], held.Calls.ToArray());
        Assert.Equal([Other, Other], _parts.Types);
    }

    [Fact]
    public void TheCallThatTakesTheDelegateRightAwayIsRead()
    {
        _parts.Calls.Add(2, new(3, Callee, 0));

        Assert.Equal([new ObjectCall(3, Callee, 0) { Opens = true }], Read(Made().Op(CilOperation.Pop))!.Value.Calls.ToArray());
    }

    // A store of another delegate to the local changes nothing: a call opened is right whichever it takes.
    [Fact]
    public void CallsAndTestsOfTheDelegateItselfAreNoCallsToOpen()
    {
        _parts.Uses.Add(4, ObjectArgumentUseKind.Invoked);
        _parts.Uses.Add(6, ObjectArgumentUseKind.Looked);

        var held = Read(Kept().Load(1).Op(CilOperation.Pop).Load(1).Op(CilOperation.Pop).Op(CilOperation.LoadNull).Local(CilOperation.StoreLocal, 1));

        Assert.Empty(held!.Value.Calls);
    }

    [Theory]
    [InlineData(nameof(ObjectArgumentUseKind.Field))]
    [InlineData(nameof(ObjectArgumentUseKind.Returned))]
    [InlineData(nameof(ObjectArgumentUseKind.Passed))]
    [InlineData(null)]
    public void OneOtherUseOfTheDelegateRefusesIt(string? use)
    {
        _parts.Calls.Add(4, new(5, Callee, 0));
        if (use is not null) _parts.Uses.Add(6, Enum.Parse<ObjectArgumentUseKind>(use));

        Assert.Null(Read(Kept().Load(1).Op(CilOperation.Pop).Load(1).Op(CilOperation.Pop)));
    }

    [Fact]
    public void ADelegateNothingKnownTakesOrWhoseAddressIsTakenIsRefused()
    {
        _parts.Calls.Add(4, new(5, Callee, 0));
        Assert.Null(Read(Kept().Local(CilOperation.LoadLocalAddress, 1).Op(CilOperation.Pop)));

        _parts.Calls.Clear();
        _parts.Untaken.Add(4);
        Assert.Null(Read(Kept().Load(1).Op(CilOperation.Pop)));
    }

    [Fact]
    public void AnObjectInNoNewDelegateIsRefused()
    {
        Assert.NotNull(Read(Kept()));
        Assert.Null(Read(Made(creation: CilOperation.Call).Local(CilOperation.StoreLocal, 1)));
        Assert.Null(Read(Made(Constructor(3, Pair)).Local(CilOperation.StoreLocal, 1)));
        Assert.Null(Read(new CilBuilder().Load(0).Op(CilOperation.LoadFunction).Op(CilOperation.NewObject).Local(CilOperation.StoreLocal, 1)));

        _parts.Untaken.Add(0);
        Assert.Null(Read(Kept()));
    }

    [Fact]
    public void EveryArgumentIsRequired()
    {
        var methods = new OperandMethodResolver();

        Assert.Throws<ArgumentNullException>("calledMethods", () => new DelegatePassageReader(null!, _parts, _parts, _parts, _parts));
        Assert.Throws<ArgumentNullException>("delegateMethods", () => new DelegatePassageReader(methods, null!, _parts, _parts, _parts));
        Assert.Throws<ArgumentNullException>("takers", () => new DelegatePassageReader(methods, _parts, null!, _parts, _parts));
        Assert.Throws<ArgumentNullException>("classifier", () => new DelegatePassageReader(methods, _parts, _parts, null!, _parts));
        Assert.Throws<ArgumentNullException>("passages", () => new DelegatePassageReader(methods, _parts, _parts, _parts, null!));
        Assert.Throws<ArgumentNullException>("method", () => _reader.Read(null!, 0));
    }

    // Other is the delegate type. The first load is taken by the creation, and any other by the instruction after it.
    private sealed class Parts : IDelegateMethodClassifier, IStackValueTakerFinder, IObjectConsumerClassifier, IObjectPassageReader
    {
        public Dictionary<int, ObjectCall> Calls { get; } = [];

        public Dictionary<int, ObjectArgumentUseKind> Uses { get; } = [];

        public HashSet<int> Untaken { get; } = [];

        public List<CliTypeIdentity> Types { get; } = [];

        public DelegateMethodKind Classify(MethodInstanceModel method) => method.DeclaringType == Other ? DelegateMethodKind.Constructor : DelegateMethodKind.None;

        public StackValueTaker? Find(ImmutableArray<CilInstruction> instructions, IReadOnlySet<int> entries, int producer, int above = 0) =>
            Untaken.Contains(producer) ? null : new(producer == 0 ? 2 : producer + 1, 0);

        public ObjectArgumentUse? Classify(ObjectReplacementMethod method, int load, int consumer, CliTypeIdentity exactType) =>
            consumer == load + 1 && exactType == Other && Uses.TryGetValue(load, out var use) ? new(use, load) : null;

        public ObjectCall? Read(ObjectReplacementMethod method, int load, CliTypeIdentity exactType)
        {
            Types.Add(exactType);
            return Calls.TryGetValue(load, out var call) ? call : null;
        }
    }
}
