// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Tests.Analysis;

// A Monitor.Exit becomes Monitor.ExitHeld where the caller's own entry of the same object provably precedes it: a lock
// statement as C# lowers it, or an argument's Enter on every path through a method without loops. Every other exit,
// in IL no C# compiler writes too, stays an Exit.
public sealed class MonitorExitPairingRewriterTests
{
    private static readonly AssemblyIdentity Assembly = new("MonitorFixture");
    private static readonly EntityKey MonitorType = new(Assembly, 0x02000001);
    private static readonly EntityKey OtherType = new(Assembly, 0x02000002);
    private static readonly MethodDefinitionModel Exit = Static(0x06000001, MonitorType, "Exit", 1);
    private static readonly MethodDefinitionModel Enter = Static(0x06000002, MonitorType, "Enter", 1);
    private static readonly MethodDefinitionModel EnterTaken = Static(0x06000003, MonitorType, "Enter", 2);
    private static readonly MethodDefinitionModel ExitHeld = Static(0x06000004, MonitorType, "ExitHeld", 1);
    // An Exit on another type, which is not Monitor's.
    private static readonly MethodDefinitionModel OtherExit = Static(0x06000005, OtherType, "Exit", 1);

    // ldarg.0; stloc obj; ldc.i4.0; stloc taken; .try { ldloc obj; ldloca taken; call Enter(object, ref bool);
    // leave end } finally { ldloc taken; brfalse done; ldloc obj; call Exit; done: endfinally } end: ret
    private static Op[] Lock(int obj = 0, int taken = 1) =>
    [
        new(CilOperation.LoadArgument, new CilOperand.Index(0)),
        new(CilOperation.StoreLocal, new CilOperand.Index(obj)),
        new(CilOperation.LoadInt32, new CilOperand.ConstantI4(0)),
        new(CilOperation.StoreLocal, new CilOperand.Index(taken)),
        new(CilOperation.LoadLocal, new CilOperand.Index(obj)),
        new(CilOperation.LoadLocalAddress, new CilOperand.Index(taken)),
        new(CilOperation.Call, Call(EnterTaken)),
        new(CilOperation.Leave, new CilOperand.BranchTarget(13)),
        new(CilOperation.LoadLocal, new CilOperand.Index(taken)),
        new(CilOperation.BranchIfFalse, new CilOperand.BranchTarget(12)),
        new(CilOperation.LoadLocal, new CilOperand.Index(obj)),
        new(CilOperation.Call, Call(Exit)),
        new(CilOperation.EndFinally, new CilOperand.None()),
        new(CilOperation.Return, new CilOperand.None()),
    ];

    private static readonly CilExceptionRegion LockFinally = new(CilExceptionRegionKind.Finally, 4, 4, 8, 5, null, null);

    // A build without optimization ends the finally with a nop before endfinally.
    private static Op[] DebugLock() => Retarget(
    [
        .. Lock()[..12],
        new(CilOperation.Nop, new CilOperand.None()),
        new(CilOperation.EndFinally, new CilOperand.None()),
        new(CilOperation.Return, new CilOperand.None()),
    ], 9, 13, 7, 14);

    public static TheoryData<string, Op[], CilExceptionRegion[], int[]> Locks
    {
        get
        {
            var cases = new TheoryData<string, Op[], CilExceptionRegion[], int[]>
            {
                { "lock statement", Lock(), [LockFinally], [11] },
                { "nop before the end", DebugLock(), [LockFinally with { HandlerLength = 6 }], [11] },
                { "one local", Lock(taken: 0), [LockFinally], [] },
                { "skip lands elsewhere", Retarget(Lock(), 9, 11), [LockFinally], [] },
                { "longer handler", Lock(), [LockFinally with { HandlerLength = 6 }], [] },
                { "try enters another local", Replace(Lock(), 4, new(CilOperation.LoadLocal, new CilOperand.Index(2))),
                    [LockFinally], [] },
                { "no reset", Replace(Lock(), 2, new(CilOperation.LoadInt32, new CilOperand.ConstantI4(1))), [LockFinally], [] },
                { "taken stored in the try", Replace(Lock(), 7, new(CilOperation.StoreLocal, new CilOperand.Index(1))),
                    [LockFinally], [] },
                { "object address taken in the try",
                    Replace(Lock(), 7, new(CilOperation.LoadLocalAddress, new CilOperand.Index(0))), [LockFinally], [] },
                // A filter, wherever it is, that stores the local (the reset's store, here).
                { "taken stored by a filter", Lock(), [LockFinally, new(CilExceptionRegionKind.Filter, 4, 4, 4, 1, null, 3)], [] },
                { "a filter that stores neither", Lock(),
                    [LockFinally, new(CilExceptionRegionKind.Filter, 4, 4, 1, 1, null, 0)], [11] },
                { "a filter without its block", Lock(),
                    [LockFinally, new(CilExceptionRegionKind.Filter, 4, 4, 1, 1, null, null)], [] },
                { "a filter starting nowhere", Lock(),
                    [LockFinally, new(CilExceptionRegionKind.Filter, 4, 4, 1, 1, null, 40)], [] },
                { "a filter ending nowhere", Lock(),
                    [LockFinally, new(CilExceptionRegionKind.Filter, 4, 4, 40, 1, null, 0)], [] },
                { "a catch", Lock(), [LockFinally with { Kind = CilExceptionRegionKind.Catch }], [] },
                { "a finally that starts nowhere", Lock(), [LockFinally with { HandlerOffset = 40 }], [] },
                { "a try that starts nowhere", Lock(), [LockFinally with { TryOffset = 40 }], [] },
                { "a try that ends nowhere", Lock(), [LockFinally with { TryLength = 40 }], [] },
                { "a try too short", Lock(), [LockFinally with { TryOffset = 6, TryLength = 2 }], [] },
                { "a try at the start", Lock(), [LockFinally with { TryOffset = 1, TryLength = 7 }], [] },
                { "a finally at the end", Lock(), [LockFinally with { HandlerOffset = 10 }], [] },
                // The finally calls another method, while an Exit no path reaches follows the method's return.
                { "the finally exits another type", [.. Replace(Lock(), 11, new(CilOperation.Call, Call(OtherExit))), Arg(0),
                    Calls(Exit), Ret()], [LockFinally], [] },
            };
            // Each instruction of the shape, as something else.
            foreach (var at in new[] { 2, 3, 4, 5, 6, 8, 9, 10, 12 })
                cases.Add($"instruction {at} a nop", Replace(Lock(), at, Nop()), [LockFinally], []);
            // A branch into the shape anywhere past the reset's constant.
            foreach (var target in new[] { 3, 4, 5, 6, 9, 10, 11 })
                cases.Add($"a branch to {target}", Replace(Lock(), 0, Branch(CilOperation.Branch, target)), [LockFinally], []);
            return cases;
        }
    }

    [Theory]
    [MemberData(nameof(Locks))]
    public void OnlyALockStatementsExitIsHeld(string name, Op[] code, CilExceptionRegion[] regions, int[] held)
    {
        _ = name;
        var body = Body(code, regions);

        var rewritten = new Fixture().Rewriter().Rewrite(body);

        AssertHeld(body, rewritten, held);
    }

    public static TheoryData<string, Op[], int[]> Arguments => new()
    {
        { "straight", [Arg(0), Calls(Enter), Arg(0), Calls(Exit), Ret()], [3] },
        { "another call between", [Arg(0), Calls(Enter), Arg(0), Calls(OtherExit), Arg(0), Calls(Exit), Ret()], [5] },
        { "exit first", [Calls(Exit), Ret()], [] },
        // Both arrive having exited.
        { "exited on both paths", [Arg(0), Calls(Enter), Arg(0), Calls(Exit), Arg(1), Branch(CilOperation.BranchIfFalse, 7), Nop(),
            Arg(0), Calls(Exit), Ret()], [3] },
        { "two branches in", [Arg(0), Calls(Enter), Arg(1), Branch(CilOperation.BranchIfFalse, 7), Arg(1),
            Branch(CilOperation.BranchIfTrue, 7), Nop(), Arg(0), Calls(Exit), Ret()], [8] },
        // Both paths into the exit entered.
        { "forward branch", [Arg(0), Calls(Enter), Arg(1), Branch(CilOperation.BranchIfFalse, 5), Nop(), Arg(0), Calls(Exit), Ret()],
            [6] },
        { "entered on one path", [Arg(1), Branch(CilOperation.BranchIfFalse, 4), Arg(0), Calls(Enter), Arg(0), Calls(Exit), Ret()],
            [] },
        { "exit too many", [Arg(0), Calls(Enter), Arg(0), Calls(Exit), Arg(0), Calls(Exit), Ret()], [3] },
        { "another argument", [Arg(0), Calls(Enter), Arg(1), Calls(Exit), Ret()], [] },
        { "loop", [Arg(0), Calls(Enter), Arg(0), Calls(Exit), Arg(1), Branch(CilOperation.BranchIfTrue, 0), Ret()], [] },
        { "branch to nowhere", [Arg(0), Calls(Enter), Arg(0), Calls(Exit), Branch(CilOperation.Branch, 40), Ret()], [] },
        { "argument stored", [Arg(0), Calls(Enter), Arg(1), new(CilOperation.StoreArgument, new CilOperand.Index(0)), Arg(0),
            Calls(Exit), Ret()], [] },
        { "argument's address taken", [Arg(0), Calls(Enter), new(CilOperation.LoadArgumentAddress, new CilOperand.Index(0)),
            new(CilOperation.Pop, new CilOperand.None()), Arg(0), Calls(Exit), Ret()], [] },
        // Past a throw only the branch arrives, having entered.
        { "past a throw", [Arg(0), Calls(Enter), Branch(CilOperation.Branch, 5), new(CilOperation.LoadNull, new CilOperand.None()),
            new(CilOperation.Throw, new CilOperand.None()), Arg(0), Calls(Exit), Ret()], [6] },
        // Code no path reaches holds nothing.
        { "unreachable", [Arg(0), Calls(Enter), Ret(), Arg(0), Calls(Exit), Ret()], [] },
        // The exit's argument could come from either path.
        { "exit branched to", [Arg(0), Calls(Enter), Arg(1), Branch(CilOperation.BranchIfFalse, 5), Arg(0), Calls(Exit), Ret()],
            [] },
        { "entry branched to", [Arg(1), Branch(CilOperation.BranchIfFalse, 3), Arg(0), Calls(Enter), Arg(0), Calls(Exit), Ret()],
            [] },
    };

    [Theory]
    [MemberData(nameof(Arguments))]
    public void OnlyAnExitEveryPathEnteredForIsHeld(string name, Op[] code, int[] held)
    {
        _ = name;
        var body = Body(code, []);

        var rewritten = new Fixture().Rewriter().Rewrite(body);

        AssertHeld(body, rewritten, held);
    }

    // A handler starts with nothing held.
    [Fact]
    public void AnExitInAHandlerIsNotHeld()
    {
        var body = Body([Arg(0), Calls(Enter), new(CilOperation.Leave, new CilOperand.BranchTarget(6)), Arg(0), Calls(Exit),
            new(CilOperation.EndFinally, new CilOperand.None()), Ret()],
            [new(CilExceptionRegionKind.Finally, 0, 3, 3, 3, null, null)]);

        var rewritten = new Fixture().Rewriter().Rewrite(body);

        Assert.Same(body, rewritten);
    }

    [Fact]
    public void AnotherTypesExitIsLeftAlone()
    {
        var body = Body([Arg(0), Calls(Enter), Arg(0), Calls(OtherExit), Ret()], []);
        var fixture = new Fixture();

        Assert.Same(body, fixture.Rewriter().Rewrite(body));
        Assert.Equal(0, fixture.Lookups);
    }

    [Fact]
    public void AMonitorWithoutExitHeldIsRefused()
    {
        var body = Body([Arg(0), Calls(Enter), Arg(0), Calls(Exit), Ret()], []);

        var error = Assert.Throws<CompilerException>(() => new Fixture(withHeld: false).Rewriter().Rewrite(body));

        Assert.Equal(DiagnosticCode.RuntimeContract, error.Diagnostic.Code);
    }

    [Fact]
    public void TheMembersAreFoundOnce()
    {
        var fixture = new Fixture();
        var rewriter = fixture.Rewriter();

        rewriter.Rewrite(Body([Arg(0), Calls(Enter), Arg(0), Calls(Exit), Ret()], []));
        rewriter.Rewrite(Body([Arg(0), Calls(Enter), Arg(0), Calls(Exit), Ret()], []));

        Assert.Equal(1, fixture.Lookups);
    }

    [Fact]
    public void TheDependenciesAreRequired()
    {
        var fixture = new Fixture();
        Assert.Throws<ArgumentNullException>(() => new MonitorExitPairingRewriter(null!, fixture, fixture, fixture, fixture));
        Assert.Throws<ArgumentNullException>(() => new MonitorExitPairingRewriter(fixture, null!, fixture, fixture, fixture));
        Assert.Throws<ArgumentNullException>(() => new MonitorExitPairingRewriter(fixture, fixture, null!, fixture, fixture));
        Assert.Throws<ArgumentNullException>(() => new MonitorExitPairingRewriter(fixture, fixture, fixture, null!, fixture));
        Assert.Throws<ArgumentNullException>(() => new MonitorExitPairingRewriter(fixture, fixture, fixture, fixture, null!));
        Assert.Throws<ArgumentNullException>(() => fixture.Rewriter().Rewrite(null!));
    }

    private static void AssertHeld(CilMethodBody body, CilMethodBody rewritten, int[] held)
    {
        if (held.Length == 0)
        {
            Assert.Same(body, rewritten);
            return;
        }
        for (var at = 0; at < body.Instructions.Length; at++)
        {
            var expected = held.Contains(at)
                ? ExitHeld
                : (body.Instructions[at].Operand as CilOperand.MethodInstance)?.Value.Definition;
            Assert.Equal(expected, (rewritten.Instructions[at].Operand as CilOperand.MethodInstance)?.Value.Definition);
        }
    }

    public sealed record Op(CilOperation Operation, CilOperand Operand);

    private static Op Arg(int index) => new(CilOperation.LoadArgument, new CilOperand.Index(index));

    private static Op Calls(MethodDefinitionModel method) => new(CilOperation.Call, Call(method));

    private static Op Branch(CilOperation operation, int target) => new(operation, new CilOperand.BranchTarget(target));

    private static Op Nop() => new(CilOperation.Nop, new CilOperand.None());

    private static Op Ret() => new(CilOperation.Return, new CilOperand.None());

    private static Op[] Replace(Op[] code, int at, Op op)
    {
        var copy = code.ToArray();
        copy[at] = op;
        return copy;
    }

    // The code with the branch at each even position of the pairs retargeted to the offset after it.
    private static Op[] Retarget(Op[] code, params int[] pairs)
    {
        var copy = code.ToArray();
        for (var index = 0; index < pairs.Length; index += 2)
            copy[pairs[index]] = copy[pairs[index]] with { Operand = new CilOperand.BranchTarget(pairs[index + 1]) };
        return copy;
    }

    // Each instruction's offset is its index.
    private static CilMethodBody Body(Op[] code, CilExceptionRegion[] regions) =>
        new(Static(0x06000010, OtherType, "Locking", 2), 4, [CliValueKind.ManagedReference, CliValueKind.I4],
            [.. code.Select((op, at) => new CilInstruction(at, at + 1, op.Operation, op.Operand))])
        {
            ExceptionRegions = [.. regions],
        };

    private static CilOperand.MethodInstance Call(MethodDefinitionModel definition) =>
        new(new(definition, CliTypeIdentity.Named(Assembly, "System.Threading", "Monitor", false), [], definition.Signature));

    private static MethodDefinitionModel Static(int token, EntityKey owner, string name, int parameters) =>
        new(new(Assembly, token), owner, name, true,
            MethodSignatureModel.Create(CliValueKind.Void, [.. Enumerable.Repeat(CliValueKind.ManagedReference, parameters)]), 0);

    private sealed class Fixture(bool withHeld = true) :
        ICalledMethodResolver, IMethodRepository, IMethodInstanceResolver, ISymbolFormatter, ITypeFinder
    {
        public int Lookups { get; private set; }

        internal MonitorExitPairingRewriter Rewriter() => new(this, this, this, this, this);

        public MethodInstanceModel? Resolve(CilInstruction instruction) => (instruction.Operand as CilOperand.MethodInstance)?.Value;

        public MethodDefinitionModel GetMethod(EntityKey key) =>
            new[] { Exit, Enter, EnterTaken, ExitHeld, OtherExit }.Single(method => method.Key == key);

        public MethodInstanceModel ResolveMethodInstance(AssemblyIdentity source, int metadataToken, string methodDisplayName,
            int ilOffset, CliGenericContext? genericContext = null)
        {
            var definition = GetMethod(new(source, metadataToken));
            return new(definition, CliTypeIdentity.Named(Assembly, "System.Threading", "Monitor", false), [], definition.Signature);
        }

        public string Format(EntityKey key) => key == MonitorType ? "System.Threading.Monitor" : "Fixture.Other";

        public string Format(MethodDefinitionModel method) => method.Name;

        public TypeDefinitionModel FindType(string fullName, string feature)
        {
            Lookups++;
            return new(MonitorType, "System.Threading", "Monitor", false, [],
                withHeld ? [Exit.Key, Enter.Key, EnterTaken.Key, ExitHeld.Key] : [Exit.Key, Enter.Key, EnterTaken.Key]);
        }
    }
}
