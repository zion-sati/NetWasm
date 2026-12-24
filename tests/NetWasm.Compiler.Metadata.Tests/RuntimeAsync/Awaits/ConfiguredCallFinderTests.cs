// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Awaits;
using static NetWasm.Compiler.Metadata.Tests.RuntimeAsync.Lowering.LoweringFixtures;

namespace NetWasm.Compiler.Metadata.Tests.RuntimeAsync.Awaits;

// An await of a call's task through ConfigureAwait with a constant, as Roslyn writes it: `call M; ldc.i4 b; callvirt
// Task.ConfigureAwait(bool); call Await(configured)`, a ValueTask's through a local.
public sealed class ConfiguredCallFinderTests
{
    private static readonly CliTypeIdentity Bool = CliTypeIdentity.Primitive("bool", CliValueKind.I4);

    private static (CilOperation, CilOperand?) Configure(CliTypeIdentity type, string name = "ConfigureAwait", params CliTypeIdentity[] parameters) =>
        (CilOperation.CallVirtual, new CilOperand.MethodInstance(Method(name, parameters: [.. parameters], declaring: type)));

    private static (CilOperation, CilOperand?) Constant(int value) => (CilOperation.LoadInt32, new CilOperand.ConstantI4(value));

    private static ConfiguredCall? Find(CilMethodBody body, int index, HashSet<int>? targets = null, bool[]? locals = null, int? accepted = 0)
    {
        var calls = new Calls(accepted);
        return new ConfiguredCallFinder().Find(body.Instructions, index, targets ?? [], locals ?? [], calls);
    }

    private static CilMethodBody TaskBody(CliTypeIdentity? type = null, int flag = 0) => Body((CilOperation.Call, null), Constant(flag),
        Configure(type ?? Task(), parameters: Bool), (CilOperation.Call, null));

    private static CilMethodBody ValueTaskBody(CliTypeIdentity type, int stored = 1, int loaded = 1) => Body((CilOperation.Call, null),
        (CilOperation.StoreLocal, new CilOperand.Index(stored)), (CilOperation.LoadLocalAddress, new CilOperand.Index(loaded)), Constant(1),
        Configure(type, parameters: Bool), (CilOperation.Call, null));

    public static TheoryData<CliTypeIdentity, int, bool> Tasks => new() { { Task(), 0, true }, { TaskOf(Integer), 1, false } };

    // The call is taken, what configured its task is dropped, and a constant false continues anywhere.
    [Theory]
    [MemberData(nameof(Tasks))]
    public void ATasksConfiguredCallIsTaken(CliTypeIdentity type, int flag, bool anywhere)
    {
        var found = Assert.IsType<ConfiguredCall>(Find(TaskBody(type, flag), 3));

        Assert.Equal((0, anywhere, type), (found.CallOffset, found.ContinuesAnywhere, found.Task));
        Assert.Equal([1, 2], found.Dropped);
    }

    public static TheoryData<CliTypeIdentity> ValueTasks => [ValueTask(), ValueTaskOf(Integer)];

    [Theory]
    [MemberData(nameof(ValueTasks))]
    public void AValueTasksConfiguredCallDropsItsLocal(CliTypeIdentity type)
    {
        var found = Assert.IsType<ConfiguredCall>(Find(ValueTaskBody(type), 5, locals: [false, true]));

        Assert.Equal((0, false, type), (found.CallOffset, found.ContinuesAnywhere, found.Task));
        Assert.Equal([1, 2, 3, 4], found.Dropped);
    }

    // A branch to the constant, the ConfigureAwait or the Await enters the pattern in its middle.
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void AnEnteredPatternIsNotTaken(int target) => Assert.Null(Find(TaskBody(), 3, [target]));

    [Fact]
    public void AnotherShapeIsNotTaken()
    {
        (CilOperation, CilOperand?) nothing = (CilOperation.Nop, null);
        CilMethodBody With(params (CilOperation, CilOperand?)[] middle) => Body([nothing, .. middle, nothing]);

        Assert.Null(Find(TaskBody(), 2));
        Assert.Null(Find(TaskBody(Class("TaskLike")), 3));
        Assert.Null(Find(TaskBody(), 3, accepted: 9));
        Assert.Null(Find(With(Constant(0), nothing), 3));
        Assert.Null(Find(With(Constant(0), Configure(Task(), "Other", Bool)), 3));
        Assert.Null(Find(With(Constant(0), Configure(Task())), 3));
        Assert.Null(Find(With(Constant(0), Configure(Task(), parameters: Integer)), 3));
        Assert.Null(Find(With(nothing, Configure(Task(), parameters: Bool)), 3));
        Assert.Null(Find(With(Constant(2), Configure(Task(), parameters: Bool)), 3));
    }

    [Fact]
    public void AnotherValueTaskShapeIsNotTaken()
    {
        bool[] locals = [false, true];
        (CilOperation, CilOperand?) nothing = (CilOperation.Nop, null);
        var address = (CilOperation.LoadLocalAddress, (CilOperand?)new CilOperand.Index(1));
        var configure = Configure(ValueTask(), parameters: Bool);

        Assert.Null(Find(TaskBody(ValueTask()), 3, locals: locals));
        Assert.Null(Find(ValueTaskBody(ValueTask()), 5, [1], locals));
        Assert.Null(Find(ValueTaskBody(ValueTask()), 5, [2], locals));
        Assert.Null(Find(Body(nothing, nothing, nothing, Constant(1), configure, nothing), 5, locals: locals));
        Assert.Null(Find(Body(nothing, nothing, address, Constant(1), configure, nothing), 5, locals: locals));
        Assert.Null(Find(ValueTaskBody(ValueTask(), stored: 0), 5, locals: locals));
        Assert.Null(Find(ValueTaskBody(ValueTask(), 2, 2), 5, locals: locals));
        Assert.Null(Find(ValueTaskBody(ValueTask(), 0, 0), 5, locals: locals));
        Assert.Null(Find(ValueTaskBody(ValueTask()), 5, locals: locals, accepted: 9));
    }

    [Fact]
    public void ItsArgumentsAreRequired()
    {
        var finder = new ConfiguredCallFinder();
        Assert.Throws<ArgumentNullException>("targets", () => finder.Find([], 0, null!, [], new Calls(0)));
        Assert.Throws<ArgumentNullException>("configuringLocals", () => finder.Find([], 0, [], null!, new Calls(0)));
        Assert.Throws<ArgumentNullException>("calls", () => finder.Find([], 0, [], [], null!));
    }

    private sealed class Calls(int? accepted) : IAwaitedCallFinder
    {
        public int? Find(ImmutableArray<CilInstruction> instructions, int index, CliTypeIdentity awaited) => index == accepted ? instructions[index].Offset : null;
    }
}
