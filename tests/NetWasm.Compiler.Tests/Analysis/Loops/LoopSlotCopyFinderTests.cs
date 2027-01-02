// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Loops;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Loops;

using static ReadHoistingTestSupport;
using Code = (CilOperation Operation, CilOperand Operand);
using Slot = (bool IsArgument, int Index);

// The locals the test's first instructions copy a slot to that the loop doesn't change, in the loop `br test; nop; body;
// test; pop; ldarg.1; brtrue 1; ret` with locals: 0 to 2 a Holder, 3 an int, 4 an object, 5 a reference to a Holder.
public sealed class LoopSlotCopyFinderTests
{
    private static readonly CliTypeIdentity ByRef = CliTypeIdentity.ManagedByReference(Holder);
    private static readonly CliTypeIdentity[] Locals = [Holder, Holder, Holder, I4, Object, ByRef, ByRef];

    [Fact]
    public void TheTestsFirstCopiesAreFound()
    {
        // Of an argument, of a local, and of a copy, which is what the first copy came from.
        Assert.Equal(new() { [0] = (true, 0) }, Found([Arg(0), Store(0), Int(1)]));
        Assert.Equal(new() { [1] = (false, 0) }, Found([Int(1), Load(0), Store(1)]));
        Assert.Equal(new() { [0] = (true, 0), [1] = (true, 0) }, Found([Arg(0), Store(0), Load(0), Store(1), Int(1)]));
        Assert.Equal(new() { [6] = (false, 5) }, Found([Load(5), Store(6), Int(1)]));
    }

    [Theory]
    [InlineData("stored again in the body")]
    [InlineData("source stored in the body")]
    [InlineData("argument stored in the body")]
    [InlineData("stored after a branch")]
    [InlineData("stored after a landing")]
    [InlineData("read before the copy")]
    [InlineData("not a copy")]
    [InlineData("a copy of an int")]
    [InlineData("a copy to another type")]
    public void ALocalThatMayHoldAnotherValueIsNoCopy(string shape)
    {
        var (test, body) = Shapes[shape];

        Assert.Empty(Found(test, body));
    }

    private static readonly Dictionary<string, (Code[] Test, Code[] Body)> Shapes = new()
    {
        ["stored again in the body"] = ([Arg(0), Store(0), Int(1)], [Op(CilOperation.LoadNull), Store(0)]),
        ["source stored in the body"] = ([Load(1), Store(0), Int(1)], [Op(CilOperation.LoadNull), Store(1)]),
        ["argument stored in the body"] = ([Arg(0), Store(0), Int(1)], [Op(CilOperation.LoadNull), (CilOperation.StoreArgument, new CilOperand.Index(0))]),
        // Test at 2: ldarg.1; brtrue 6; ldarg.0; stloc.0; ldc.
        ["stored after a branch"] = ([Arg(1), To(CilOperation.BranchIfTrue, 6), Arg(0), Store(0), Int(1)], []),
        // The body, at 2 and 3, branches past the test's first instruction, at 4.
        ["stored after a landing"] = ([Op(CilOperation.Nop), Arg(0), Store(0), Int(1)], [Arg(1), To(CilOperation.BranchIfTrue, 5)]),
        ["read before the copy"] = ([Load(0), Op(CilOperation.Pop), Arg(0), Store(0), Int(1)], []),
        ["not a copy"] = ([Op(CilOperation.LoadNull), Store(0), Int(1)], []),
        ["a copy of an int"] = ([Arg(1), Store(3), Int(1)], []),
        ["a copy to another type"] = ([Arg(0), Store(4), Int(1)], []),
    };

    // A slot something takes the address of can change without a store the loop shows, and a pinned local keeps its object.
    [Fact]
    public void AnExposedSlotOrAPinnedLocalIsNoCopy()
    {
        Code[] test = [Load(1), Store(0), Int(1)];

        Assert.Empty(Found(test, exposed: [(false, 0)]));
        Assert.Empty(Found(test, exposed: [(false, 1)]));
        Assert.Empty(Found(test, pinned: 0));
        Assert.Single(Found(test, pinned: 1));
    }

    // The test starts inside a try the loop's jump is outside of: a handler may run before the copy.
    [Fact]
    public void ACopyInAnotherProtectedBlockIsNone() =>
        Assert.Empty(Found([Arg(0), Store(0), Int(1)], regions: [LoopLayouts.Catch(2, 2, 7, 1)]));

    [Fact]
    public void MissingArgumentsFail()
    {
        var finder = new LoopSlotCopyFinder(new SlotDeclaredTypeReader(new ArgumentTypeReader()));
        var (body, loop) = Loop([Int(1)]);
        var layout = new MethodBranchLayoutReader(new NonFallthroughEntryFinder()).Read(body);

        Assert.Throws<ArgumentNullException>(() => new LoopSlotCopyFinder(null!));
        Assert.Throws<ArgumentNullException>(() => finder.Find(null!, layout, loop, new HashSet<Slot>()));
        Assert.Throws<ArgumentNullException>(() => finder.Find(body, null!, loop, new HashSet<Slot>()));
        Assert.Throws<ArgumentNullException>(() => finder.Find(body, layout, loop, null!));
    }

    private static Dictionary<int, Slot> Found(Code[] test, Code[]? body = null, HashSet<Slot>? exposed = null, int? pinned = null,
        CilExceptionRegion[]? regions = null)
    {
        var (method, loop) = Loop(test, body, locals: Locals, regions: regions);
        if (pinned is { } local) method = method with { PinnedLocals = [local] };
        return new LoopSlotCopyFinder(new SlotDeclaredTypeReader(new ArgumentTypeReader()))
            .Find(method, new MethodBranchLayoutReader(new NonFallthroughEntryFinder()).Read(method), loop, exposed ?? [])
            .ToDictionary();
    }

    private static Code Load(int local) => Local(CilOperation.LoadLocal, local);

    private static Code Store(int local) => Local(CilOperation.StoreLocal, local);
}
