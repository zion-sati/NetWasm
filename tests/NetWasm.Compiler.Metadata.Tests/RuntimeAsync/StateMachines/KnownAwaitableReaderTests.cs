// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.StateMachines;
using static NetWasm.Compiler.Metadata.Tests.RuntimeAsync.Lowering.LoweringFixtures;
using static NetWasm.Compiler.Metadata.Tests.RuntimeAsync.StateMachines.StateMachineFixtures;

namespace NetWasm.Compiler.Metadata.Tests.RuntimeAsync.StateMachines;

public sealed class KnownAwaitableReaderTests
{
    private static readonly bool[] Temporaries = [false, false, true];

    private static KnownAwaitable? Read(ImmutableArray<CilInstruction> code, AwaitSuspension? suspension = null,
        bool[]? temporaries = null, bool fieldsStay = false) =>
        new KnownAwaitableReader().Read(code, suspension ?? Suspension, temporaries ?? Temporaries, fieldsStay);

    private static CliTypeIdentity Named(string name, bool isStruct, string space) => isStruct ? Struct(name, space) : Class(name, space);

    // A struct goes through a temporary, so its await starts at the temporary's store.
    [Theory]
    [InlineData("Task", false, "System.Threading.Tasks", 2)]
    [InlineData("ValueTask", true, "System.Threading.Tasks", 0)]
    [InlineData("ConfiguredTaskAwaitable", true, "System.Runtime.CompilerServices", 0)]
    [InlineData("ConfiguredValueTaskAwaitable", true, "System.Runtime.CompilerServices", 0)]
    public void ATaskIsReadFromItsGetAwaiterAndAStructFromItsTemporary(string name, bool isStruct, string space, int first)
    {
        var type = Named(name, isStruct, space);
        Assert.Equal(new KnownAwaitable(first, type), Read(Awaiting(type)));

        var generic = CliTypeIdentity.GenericInstantiation(Named(name + "`1", isStruct, space), [Integer]);
        Assert.Equal(new KnownAwaitable(first, generic), Read(Awaiting(generic)));
    }

    [Fact]
    public void AVirtualGetAwaiterIsRead() =>
        Assert.NotNull(Read(With(Awaiting(Task()), 2, CilOperation.CallVirtual, Calls("GetAwaiter", Task()))));

    // The result goes to a field: its address before the GetResult keeps the await in place only where the access stays.
    [Fact]
    public void AnAwaitWhoseFieldAccessStaysIsNotRead()
    {
        Assert.Null(Read(Awaiting(Task()), fieldsStay: true));
        Assert.NotNull(Read(Awaiting(Task()), Suspension with { ResumeEnd = 16 }, fieldsStay: true));
    }

    [Fact]
    public void AnyOtherAwaiterIsNotRead()
    {
        var code = Awaiting(Task());

        Assert.Null(Read(Awaiting(Class("Custom"))));
        Assert.Null(Read(Awaiting(CliTypeIdentity.GenericParameter(true, 0))));
        Assert.Null(Read(With(code, 3, CilOperation.Nop)));
        Assert.Null(Read(With(code, 3, CilOperation.StoreLocal, Slot(2))));
        Assert.Null(Read(With(code, 2, CilOperation.Nop)));
        Assert.Null(Read(With(code, 2, CilOperation.Call, Calls("Other", Task()))));
        Assert.Null(Read(code, Suspension with { Start = 4 }));
    }

    // The temporary: stored and addressed right before, the same local, and used nowhere else.
    [Fact]
    public void AStructWithoutItsTemporaryIsNotRead()
    {
        var code = Awaiting(ValueTask());

        Assert.Null(Read(code, temporaries: [false, false, false]));
        Assert.Null(Read(With(code, 0, CilOperation.Nop)));
        Assert.Null(Read(With(code, 0, CilOperation.StoreLocal, Slot(1))));
        Assert.Null(Read(With(code, 1, CilOperation.Nop)));
        Assert.Null(Read(code[1..], new AwaitSuspension(6, 1, 14, 15)));
    }

    [Fact]
    public void TemporariesAreRequired() =>
        Assert.Throws<ArgumentNullException>("temporaries", () => new KnownAwaitableReader().Read([], Suspension, null!, false));
}
