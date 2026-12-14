// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Arrays;
using NetWasm.Compiler.Analysis.NullChecks;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests;

// The planner over in-memory bodies: which reads and writes through managed addresses need no null check.
public sealed partial class ByRefNullCheckPlannerTests
{
    private const CliValueKind Address = CliValueKind.ManagedAddress;
    private const CliValueKind Reference = CliValueKind.ManagedReference;
    private const CliValueKind Integer = CliValueKind.I4;
    private const CliValueKind Native = CliValueKind.NativeInt;
    private const CliValueKind Long = CliValueKind.I8;
    private const CliValueKind Struct = CliValueKind.ValueType;

    private static readonly AssemblyIdentity Assembly = new("ByRefNullCheckUnitTests");
    private static readonly CliTypeIdentity Int32 = CliTypeIdentity.Primitive("i4", Integer);
    private static readonly CliTypeIdentity Pair = CliTypeIdentity.Named(Assembly, "Test", "Pair", isValueType: true);
    private static readonly MethodInstanceModel Owner = Method(0x06000001, "Run", CliValueKind.Void);
    private static readonly MethodInstanceModel Add = Method(0x06000002, "Add", Address, Address, Integer);
    private static readonly MethodInstanceModel DataReference = Method(0x06000003, "GetArrayDataReference", Address, Reference);
    private static readonly MethodInstanceModel Read = Method(0x06000004, "Read", Address, Address);
    private static readonly CliTypeIdentity UInt64 = CliTypeIdentity.Primitive("u8", Long);
    // Unsafe.Add<ulong> by an int and by a native int, Unsafe.AddByteOffset and a call whose int is unknown.
    private static readonly MethodInstanceModel AddElements = Generic(0x06000005, "Add", UInt64, Address, Address, Integer);
    private static readonly MethodInstanceModel AddNativeElements = Generic(0x06000006, "Add", UInt64, Address, Address, Native);
    private static readonly MethodInstanceModel AddBytes = Generic(0x06000007, "AddByteOffset", UInt64, Address, Address, Native);
    private static readonly MethodInstanceModel Unknown = Method(0x06000008, "Unknown", Integer);
    // Unsafe.As<byte, ulong> and Unsafe.ByteOffset, which measures a distance rather than offsetting.
    private static readonly MethodInstanceModel Retype = Generic(0x06000009, "As", UInt64, Address, Address);
    private static readonly MethodInstanceModel Distance = Generic(0x0600000a, "ByteOffset", UInt64, Native, Address, Address);
    // A static whose initial data is 16 bytes, two ulongs, and one without initial data.
    private static readonly CilOperand Table = StaticData(16);
    private static readonly CilOperand Plain = StaticData(0);
    private static readonly CilOperand Field = new CilOperand.Entity(new EntityKey(Assembly, 0x04000001));
    private static readonly CilOperand Value = new CilOperand.TypeIdentity(Int32);
    private static readonly CilOperand Rank2 = new CilOperand.TypeIdentity(CliTypeIdentity.Array(Int32, 2));
    private static readonly CilOperand None = new CilOperand.None();

    // The address of a local, argument, static, array element or field, or of a box's value, is never null.
    public static TheoryData<(CilOperation, CilOperand)[], ImmutableArray<CliValueKind>[], int> Sources() => new()
    {
        // ldloca.0; ldobj; pop; ret
        { [(CilOperation.LoadLocalAddress, Index(0)), (CilOperation.LoadObject, Value), (CilOperation.Pop, None), (CilOperation.Return, None)],
            [[], [Address], [Integer], []], 1 },
        // ldarga.1; ldobj; pop; ret
        { [(CilOperation.LoadArgumentAddress, Index(1)), (CilOperation.LoadObject, Value), (CilOperation.Pop, None), (CilOperation.Return, None)],
            [[], [Address], [Integer], []], 1 },
        // ldsflda; ldobj; pop; ret
        { [(CilOperation.LoadStaticFieldAddress, Field), (CilOperation.LoadObject, Value), (CilOperation.Pop, None), (CilOperation.Return, None)],
            [[], [Address], [Integer], []], 1 },
        // ldarg.0; ldc.i4 0; ldelema; ldobj; pop; ret
        { [(CilOperation.LoadArgument, Index(0)), (CilOperation.LoadInt32, new CilOperand.ConstantI4(0)),
            (CilOperation.LoadArrayElementAddress, Value), (CilOperation.LoadObject, Value), (CilOperation.Pop, None), (CilOperation.Return, None)],
            [[], [Reference], [Reference, Integer], [Address], [Integer], []], 3 },
        // ldarg.0; ldc.i4 0; ldc.i4 1; call int32[,]::Address; ldobj; pop; ret (a rank-two element's address)
        { [(CilOperation.LoadArgument, Index(0)), (CilOperation.LoadInt32, new CilOperand.ConstantI4(0)),
            (CilOperation.LoadInt32, new CilOperand.ConstantI4(1)), (CilOperation.LoadRectangularArrayElementAddress, Rank2),
            (CilOperation.LoadObject, Value), (CilOperation.Pop, None), (CilOperation.Return, None)],
            [[], [Reference], [Reference, Integer], [Reference, Integer, Integer], [Address], [Integer], []], 4 },
        // ldarg.0; ldflda; ldobj; pop; ret
        { [(CilOperation.LoadArgument, Index(0)), (CilOperation.LoadFieldAddress, Field), (CilOperation.LoadObject, Value), (CilOperation.Pop, None),
            (CilOperation.Return, None)], [[], [Reference], [Address], [Integer], []], 2 },
        // ldarg.0; unbox; ldobj; pop; ret
        { [(CilOperation.LoadArgument, Index(0)), (CilOperation.Unbox, Value), (CilOperation.LoadObject, Value), (CilOperation.Pop, None),
            (CilOperation.Return, None)], [[], [Reference], [Address], [Integer], []], 2 },
        // ldarg.0; call GetArrayDataReference; ldobj; pop; ret
        { [(CilOperation.LoadArgument, Index(0)), (CilOperation.Call, new CilOperand.MethodInstance(DataReference)), (CilOperation.LoadObject, Value),
            (CilOperation.Pop, None), (CilOperation.Return, None)], [[], [Reference], [Address], [Integer], []], 2 },
        // ldloca.0; dup; pop; ldobj; pop; ret
        { [(CilOperation.LoadLocalAddress, Index(0)), (CilOperation.Duplicate, None), (CilOperation.Pop, None), (CilOperation.LoadObject, Value),
            (CilOperation.Pop, None), (CilOperation.Return, None)], [[], [Address], [Address, Address], [Address], [Integer], []], 3 },
        // ldloca.0; ldarg.1; brfalse 3; ldobj; pop; ret: a non-null address the stack carries into the next block
        { [(CilOperation.LoadLocalAddress, Index(0)), (CilOperation.LoadArgument, Index(1)),
            (CilOperation.BranchIfFalse, new CilOperand.BranchTarget(3)), (CilOperation.LoadObject, Value), (CilOperation.Pop, None),
            (CilOperation.Return, None)], [[], [Address], [Address, Integer], [Address], [Integer], []], 3 },
        // ldarg.1; stloc.0; ldloc.0; ldobj; pop; ldloc.0; ldobj; pop; ret: the second access through a local the block
        // stored, which the first showed non-null
        { [(CilOperation.LoadArgument, Index(1)), (CilOperation.StoreLocal, Index(0)), (CilOperation.LoadLocal, Index(0)),
            (CilOperation.LoadObject, Value), (CilOperation.Pop, None), (CilOperation.LoadLocal, Index(0)), (CilOperation.LoadObject, Value),
            (CilOperation.Pop, None), (CilOperation.Return, None)],
            [[], [Address], [], [Address], [Integer], [], [Address], [Integer], []], 6 },
        // ldloca.1; stloc.0; ldloc.0; ldobj; pop; ret: a local the block stored a non-null address to
        { [(CilOperation.LoadLocalAddress, Index(1)), (CilOperation.StoreLocal, Index(0)), (CilOperation.LoadLocal, Index(0)),
            (CilOperation.LoadObject, Value), (CilOperation.Pop, None), (CilOperation.Return, None)],
            [[], [Address], [], [Address], [Integer], []], 3 },
    };

    [Theory]
    [MemberData(nameof(Sources))]
    public void AddressesThatCannotBeNullAreProven((CilOperation, CilOperand)[] code, ImmutableArray<CliValueKind>[] stacks, int access) =>
        Assert.Equal([access], Plan(Flow(code, stacks)));

    // An argument's address, a call's and Unsafe's offsetting of one, may be null, as may an offset from a local's
    // address (an access throws where the address it computes is 0, which an offset can reach); an unmanaged pointer
    // and an object reference are not this planner's to prove.
    public static TheoryData<(CilOperation, CilOperand)[], ImmutableArray<CliValueKind>[]> Unknowns() => new()
    {
        // ldarg.1; ldobj; pop; ret
        { [(CilOperation.LoadArgument, Index(1)), (CilOperation.LoadObject, Value), (CilOperation.Pop, None), (CilOperation.Return, None)],
            [[], [Address], [Integer], []] },
        // ldloca.0; ldc.i4 1; call Unsafe.Add; ldobj; pop; ret: an offset from a local's address
        { [(CilOperation.LoadLocalAddress, Index(0)), (CilOperation.LoadInt32, new CilOperand.ConstantI4(1)),
            (CilOperation.Call, new CilOperand.MethodInstance(Add)), (CilOperation.LoadObject, Value), (CilOperation.Pop, None), (CilOperation.Return, None)],
            [[], [Address], [Address, Integer], [Address], [Integer], []] },
        // ldarg.1; unaligned. 1; ldobj; pop; ldarg.1; ldobj; pop; ret: an unaligned access is not checked, so it proves
        // nothing about the plain access after it
        { [(CilOperation.LoadArgument, Index(1)), (CilOperation.Unaligned, Index(1)), (CilOperation.LoadObject, Value), (CilOperation.Pop, None),
            (CilOperation.LoadArgument, Index(1)), (CilOperation.LoadObject, Value), (CilOperation.Pop, None), (CilOperation.Return, None)],
            [[], [Address], [Address], [Integer], [], [Address], [Integer], []] },
        // ldarg.1; stloc.0; ldloc.0; ldobj; pop; ldarg.2; stloc.0; ldloc.0; ldobj; pop; ret: the local stored again
        // between the accesses, after a first access the planner cannot prove either
        { [(CilOperation.LoadArgument, Index(1)), (CilOperation.StoreLocal, Index(0)), (CilOperation.LoadLocal, Index(0)),
            (CilOperation.LoadObject, Value), (CilOperation.Pop, None), (CilOperation.LoadArgument, Index(2)), (CilOperation.StoreLocal, Index(0)),
            (CilOperation.LoadLocal, Index(0)), (CilOperation.LoadObject, Value), (CilOperation.Pop, None), (CilOperation.Return, None)],
            [[], [Address], [], [Address], [Integer], [], [Address], [], [Address], [Integer], []] },
        // ldarg.1; call Read; ldobj; pop; ret: a call that is not an intrinsic
        { [(CilOperation.LoadArgument, Index(1)), (CilOperation.Call, new CilOperand.MethodInstance(Read)), (CilOperation.LoadObject, Value),
            (CilOperation.Pop, None), (CilOperation.Return, None)], [[], [Address], [Address], [Integer], []] },
        // ldarg.1; ldc.i4 1; call Unsafe.Add; ldobj; pop; ret
        { [(CilOperation.LoadArgument, Index(1)), (CilOperation.LoadInt32, new CilOperand.ConstantI4(1)),
            (CilOperation.Call, new CilOperand.MethodInstance(Add)), (CilOperation.LoadObject, Value), (CilOperation.Pop, None), (CilOperation.Return, None)],
            [[], [Address], [Address, Integer], [Address], [Integer], []] },
        // ldarga.1; pop; ldarg.1; ldobj; pop; ldarg.1; ldobj; pop; ret: an argument exposed by address is not followed
        { [(CilOperation.LoadArgumentAddress, Index(1)), (CilOperation.Pop, None), (CilOperation.LoadArgument, Index(1)), (CilOperation.LoadObject, Value),
            (CilOperation.Pop, None), (CilOperation.LoadArgument, Index(1)), (CilOperation.LoadObject, Value), (CilOperation.Pop, None),
            (CilOperation.Return, None)], [[], [Address], [], [Address], [Integer], [], [Address], [Integer], []] },
        // ldarg.1; ldarg.2; starg.1; ldobj; pop; ret: the value loaded before the store is the old one
        { [(CilOperation.LoadArgument, Index(1)), (CilOperation.LoadArgument, Index(2)), (CilOperation.StoreArgument, Index(1)),
            (CilOperation.LoadObject, Value), (CilOperation.Pop, None), (CilOperation.Return, None)],
            [[], [Address], [Address, Address], [Address], [Integer], []] },
        // ldarg.3; ldobj; pop; ret: an unmanaged pointer
        { [(CilOperation.LoadArgument, Index(3)), (CilOperation.LoadObject, Value), (CilOperation.Pop, None), (CilOperation.Return, None)],
            [[], [CliValueKind.NativeInt], [Integer], []] },
        // ldarg.0; ldfld; pop; ret: an object reference
        { [(CilOperation.LoadArgument, Index(0)), (CilOperation.LoadField, Field), (CilOperation.Pop, None), (CilOperation.Return, None)],
            [[], [Reference], [Integer], []] },
        // ldloca.0; ldarg.1; cpobj; ret: one of two addresses may be null
        { [(CilOperation.LoadLocalAddress, Index(0)), (CilOperation.LoadArgument, Index(1)), (CilOperation.CopyObject, Value), (CilOperation.Return, None)],
            [[], [Address], [Address, Address], []] },
    };

    [Theory]
    [MemberData(nameof(Unknowns))]
    public void AddressesThatMayBeNullAreNotProven((CilOperation, CilOperand)[] code, ImmutableArray<CliValueKind>[] stacks) =>
        Assert.Empty(Plan(Flow(code, stacks)));

    // Every address an instruction dereferences: both of cpobj's, and the receiver of a value type's field.
    [Theory]
    [InlineData(CilOperation.CopyObject)]
    [InlineData(CilOperation.StoreObject)]
    [InlineData(CilOperation.StoreField)]
    [InlineData(CilOperation.InitializeObject)]
    [InlineData(CilOperation.LoadField)]
    public void EachDereferencingInstructionIsProvenWithItsAddresses(CilOperation operation)
    {
        // ldloca.0; ldloca.1 or ldc.i4 1 (as the instruction takes); the instruction; ret
        (CilOperation, CilOperand)[] code = operation switch
        {
            CilOperation.CopyObject => [(CilOperation.LoadLocalAddress, Index(0)), (CilOperation.LoadLocalAddress, Index(1)), (operation, Value),
                (CilOperation.Return, None)],
            CilOperation.StoreObject => [(CilOperation.LoadLocalAddress, Index(0)), (CilOperation.LoadInt32, new CilOperand.ConstantI4(1)),
                (operation, Value), (CilOperation.Return, None)],
            CilOperation.StoreField => [(CilOperation.LoadLocalAddress, Index(0)), (CilOperation.LoadInt32, new CilOperand.ConstantI4(1)),
                (operation, Field), (CilOperation.Return, None)],
            CilOperation.InitializeObject => [(CilOperation.LoadLocalAddress, Index(0)), (CilOperation.Nop, None), (operation, Value),
                (CilOperation.Return, None)],
            _ => [(CilOperation.LoadLocalAddress, Index(0)), (CilOperation.Nop, None), (operation, Field), (CilOperation.Pop, None),
                (CilOperation.Return, None)],
        };
        ImmutableArray<CliValueKind>[] stacks = operation switch
        {
            CilOperation.CopyObject => [[], [Address], [Address, Address], []],
            CilOperation.StoreObject or CilOperation.StoreField => [[], [Address], [Address, Integer], []],
            CilOperation.InitializeObject => [[], [Address], [Address], []],
            _ => [[], [Address], [Address], [Integer], []],
        };

        Assert.Equal([2], Plan(Flow(code, stacks)));
    }

    // Past a dereference the argument it read is non-null: later in the block, and in the blocks that block strictly
    // dominates when every store of the argument is non-null. Storing back its own value, read after its block
    // dereferenced it, keeps it non-null; storing argument 0's maybe-null address does not. The reads are of a struct of
    // unknown size, which shows nothing reached (the reached-address rule would prove the read at 9 through the one edge
    // into its block).
    [Theory]
    [InlineData(null, true)]
    [InlineData(1, true)]
    [InlineData(0, false)]
    public void ADereferencedArgumentIsProvenWhereTheDereferenceDominates(int? storedFrom, bool proven)
    {
        // 0 ldarg.1; 1 ldobj; 2 pop; 3 ldarg.1; 4 ldobj; 5 pop; 6 ldarg.2; 7 brfalse 13; 8 ldarg.1; 9 ldobj; 10 pop;
        // 11 (ldarg storedFrom; starg.1 or nop; nop); 13 ret
        var stored = storedFrom is not null;
        var code = new (CilOperation, CilOperand)[]
        {
            (CilOperation.LoadArgument, Index(1)), (CilOperation.LoadObject, Sized), (CilOperation.Pop, None),
            (CilOperation.LoadArgument, Index(1)), (CilOperation.LoadObject, Sized), (CilOperation.Pop, None),
            (CilOperation.LoadArgument, Index(2)), (CilOperation.BranchIfFalse, new CilOperand.BranchTarget(13)),
            (CilOperation.LoadArgument, Index(1)), (CilOperation.LoadObject, Sized), (CilOperation.Pop, None),
            storedFrom is { } from ? (CilOperation.LoadArgument, Index(from)) : (CilOperation.Nop, None),
            stored ? (CilOperation.StoreArgument, Index(1)) : (CilOperation.Nop, None),
            (CilOperation.Return, None),
        };
        ImmutableArray<CliValueKind>[] stacks =
        [
            [], [Address], [Struct], [], [Address], [Struct], [], [Integer], [], [Address], [Struct], [],
            stored ? [Address] : [], [],
        ];

        var plan = Plan(Flow(code, stacks));

        Assert.DoesNotContain(1, plan);
        Assert.Contains(4, plan);
        Assert.Equal(proven, plan.Contains(9));
    }

    // An argument no caller passes null holds a non-null address wherever it is read, past a branch too, when the method
    // never stores it and never takes its address; one the method stores a maybe-null address to, or whose address it
    // takes, is not followed past the method's first block, and one not recorded proves nothing.
    [Theory]
    [InlineData("never stored", true, true)]
    [InlineData("stored", true, false)]
    [InlineData("exposed", true, false)]
    [InlineData("never stored", false, false)]
    public void AnArgumentNoCallerPassesNullIsProvenWhereverTheMethodKeepsIt(string tail, bool recorded, bool proven)
    {
        // 0 ldarg.2; 1 brfalse 5; 2 ldarg.1; 3 ldobj; 4 pop; 5 (nop; nop | ldarg.0; starg.1 | ldarga.1; pop); 7 ret
        var code = new (CilOperation, CilOperand)[]
        {
            (CilOperation.LoadArgument, Index(2)), (CilOperation.BranchIfFalse, new CilOperand.BranchTarget(5)),
            (CilOperation.LoadArgument, Index(1)), (CilOperation.LoadObject, Value), (CilOperation.Pop, None),
            tail switch
            {
                "stored" => (CilOperation.LoadArgument, Index(0)),
                "exposed" => (CilOperation.LoadArgumentAddress, Index(1)),
                _ => (CilOperation.Nop, None),
            },
            tail switch
            {
                "stored" => (CilOperation.StoreArgument, Index(1)),
                "exposed" => (CilOperation.Pop, None),
                _ => (CilOperation.Nop, None),
            },
            (CilOperation.Return, None),
        };
        ImmutableArray<CliValueKind>[] stacks =
            [[], [Integer], [], [Address], [Integer], [], tail == "never stored" ? [] : [Address], []];

        var plan = Plan(Flow(code, stacks, nonNullArguments: recorded ? [1] : []));

        Assert.Equal(proven, plan.Contains(3));
    }

    // An argument no caller passes null that the method never stores holds its caller's address in a handler too, which
    // the dominance from the method's start does not reach; one the method may store null to proves nothing there.
    [Theory]
    [InlineData(false, true, true)]
    [InlineData(true, true, false)]
    [InlineData(false, false, false)]
    public void ANeverStoredArgumentNoCallerPassesNullIsProvenInAHandler(bool stored, bool recorded, bool proven)
    {
        // try { 0 ldarg.2; 1 brfalse 4; 2 (ldarg.0; starg.1 | nop; nop); 4 leave 9 } finally { 5 ldarg.1; 6 ldobj; 7 pop;
        // 8 endfinally } 9 ret
        var code = new (CilOperation, CilOperand)[]
        {
            (CilOperation.LoadArgument, Index(2)), (CilOperation.BranchIfFalse, new CilOperand.BranchTarget(4)),
            stored ? (CilOperation.LoadArgument, Index(0)) : (CilOperation.Nop, None),
            stored ? (CilOperation.StoreArgument, Index(1)) : (CilOperation.Nop, None),
            (CilOperation.Leave, new CilOperand.BranchTarget(9)),
            (CilOperation.LoadArgument, Index(1)), (CilOperation.LoadObject, Value), (CilOperation.Pop, None),
            (CilOperation.EndFinally, None), (CilOperation.Return, None),
        };
        ImmutableArray<CliValueKind>[] stacks = [[], [Integer], [], stored ? [Address] : [], [], [], [Address], [Integer], [], []];

        var plan = Plan(Flow(code, stacks, regions: [new CilExceptionRegion(CilExceptionRegionKind.Finally, 0, 5, 5, 4, null, null)],
            nonNullArguments: recorded ? [1] : []));

        Assert.Equal(proven, plan.Contains(6));
    }

    // An argument no caller passes null that the method stores holds a non-null address from the method's start to the
    // store, and nothing is known of it after.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AStoredArgumentNoCallerPassesNullIsProvenUntilItsStore(bool recorded)
    {
        // 0 ldarg.1; 1 ldobj; 2 pop; 3 ldarg.0; 4 starg.1; 5 ldarg.1; 6 ldobj; 7 pop; 8 ret
        var code = new (CilOperation, CilOperand)[]
        {
            (CilOperation.LoadArgument, Index(1)), (CilOperation.LoadObject, Value), (CilOperation.Pop, None),
            (CilOperation.LoadArgument, Index(0)), (CilOperation.StoreArgument, Index(1)),
            (CilOperation.LoadArgument, Index(1)), (CilOperation.LoadObject, Value), (CilOperation.Pop, None),
            (CilOperation.Return, None),
        };
        ImmutableArray<CliValueKind>[] stacks = [[], [Address], [Integer], [], [Address], [], [Address], [Integer], []];

        var plan = Plan(Flow(code, stacks, nonNullArguments: recorded ? [1] : []));

        Assert.Equal(recorded, plan.Contains(1));
        Assert.DoesNotContain(6, plan);
    }

    // Where a branch enters the method's first block, a stored argument may hold what the store put there, so its
    // caller's address proves nothing in that block.
    [Fact]
    public void AStoredArgumentNoCallerPassesNullIsNotProvenWhereABranchReentersTheStart()
    {
        // 0 ldarg.1; 1 ldobj; 2 pop; 3 ldarg.0; 4 starg.1; 5 ldarg.2; 6 brtrue 0; 7 ret
        var code = new (CilOperation, CilOperand)[]
        {
            (CilOperation.LoadArgument, Index(1)), (CilOperation.LoadObject, Value), (CilOperation.Pop, None),
            (CilOperation.LoadArgument, Index(0)), (CilOperation.StoreArgument, Index(1)),
            (CilOperation.LoadArgument, Index(2)), (CilOperation.BranchIfTrue, new CilOperand.BranchTarget(0)),
            (CilOperation.Return, None),
        };
        ImmutableArray<CliValueKind>[] stacks = [[], [Address], [Integer], [], [Address], [], [Integer], []];

        var plan = Plan(Flow(code, stacks, nonNullArguments: [1]));

        Assert.DoesNotContain(1, plan);
    }

    // A recorded argument's index says nothing of the local with the same index.
    [Fact]
    public void ALocalIsNotTheArgumentNoCallerPassesNull()
    {
        // 0 ldarg.2; 1 brfalse 5; 2 ldloc.0; 3 ldobj; 4 pop; 5 ret
        var code = new (CilOperation, CilOperand)[]
        {
            (CilOperation.LoadArgument, Index(2)), (CilOperation.BranchIfFalse, new CilOperand.BranchTarget(5)),
            (CilOperation.LoadLocal, Index(0)), (CilOperation.LoadObject, Value), (CilOperation.Pop, None),
            (CilOperation.Return, None),
        };
        ImmutableArray<CliValueKind>[] stacks = [[], [Integer], [], [Address], [Integer], []];

        var plan = Plan(Flow(code, stacks, nonNullArguments: [0]));

        Assert.DoesNotContain(3, plan);
    }

    // A local stored once, with a non-null address, in a block that dominates the read holds one there.
    [Theory]
    [InlineData(true, true)]
    [InlineData(false, false)]
    public void ALocalStoredOnceWithANonNullAddressIsProvenWhereTheStoreDominates(bool nonNull, bool proven)
    {
        // 0 ldloca.1 or ldarg.1; 1 stloc.0; 2 ldarg.2; 3 brfalse 7; 4 ldloc.0; 5 ldobj; 6 pop; 7 ret
        var code = new (CilOperation, CilOperand)[]
        {
            nonNull ? (CilOperation.LoadLocalAddress, Index(1)) : (CilOperation.LoadArgument, Index(1)), (CilOperation.StoreLocal, Index(0)),
            (CilOperation.LoadArgument, Index(2)), (CilOperation.BranchIfFalse, new CilOperand.BranchTarget(7)),
            (CilOperation.LoadLocal, Index(0)), (CilOperation.LoadObject, Value), (CilOperation.Pop, None), (CilOperation.Return, None),
        };

        Assert.Equal(proven, Plan(Flow(code, [[], [Address], [], [Integer], [], [Address], [Integer], []])).Contains(5));
    }

    // Without an entry stack, or across an instruction it does not follow, the planner no longer knows what the stack
    // holds.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void UnknownStacksProveNothing(bool missingStack)
    {
        // ldloca.0; dup; ldc.i4 0 (or calli, unfollowed); pop; ldobj; pop; ret
        var flow = Flow([(CilOperation.LoadLocalAddress, Index(0)), (CilOperation.Duplicate, None),
            missingStack
                ? (CilOperation.LoadInt32, new CilOperand.ConstantI4(0))
                : (CilOperation.CallIndirect, new CilOperand.CallSite(MethodSignatureModel.Create(CliValueKind.NativeInt))),
            (CilOperation.Pop, None), (CilOperation.LoadObject, Value), (CilOperation.Pop, None), (CilOperation.Return, None)],
            [[], [Address], [Address, Address], [Address, missingStack ? Address : CliValueKind.NativeInt], [Address], [Integer], []],
            omitted: missingStack ? 4 : null);

        Assert.DoesNotContain(4, Plan(flow));
    }

    // In a method with exception handlers an access through a local's own address is proven, as in one without.
    // An offset a range keeps within a static's initial data, as a port reads a table by a masked index, leaves an
    // address no more 0 than the data's own: an int offset, a native one read before its conversion, a byte offset,
    // and further offsets from the first, carried by dup and by a local the block stored, as long as each stays in
    // what is left of the data.
    public static TheoryData<string, (CilOperation, CilOperand)[], ImmutableArray<CliValueKind>[], int[]> TableReads() => new()
    {
        // ldsflda Table; ldc.i4 1; call Add; ldobj; pop; ret
        { "int index", [(CilOperation.LoadStaticFieldAddress, Table), (CilOperation.LoadInt32, new CilOperand.ConstantI4(1)), Call(AddElements),
            (CilOperation.LoadObject, Value), (CilOperation.Pop, None), (CilOperation.Return, None)],
            [[], [Address], [Address, Integer], [Address], [Integer], []], [3] },
        // ldsflda Table; call Unknown; ldc.i4 1; and; call Add; ldobj; pop; ret: a masked index
        { "masked index", [(CilOperation.LoadStaticFieldAddress, Table), Call(Unknown), (CilOperation.LoadInt32, new CilOperand.ConstantI4(1)),
            (CilOperation.BitwiseAnd, None), Call(AddElements), (CilOperation.LoadObject, Value), (CilOperation.Pop, None), (CilOperation.Return, None)],
            [[], [Address], [Address, Integer], [Address, Integer, Integer], [Address, Integer], [Address], [Integer], []], [5] },
        // ldsflda Table; call Unknown; ldc.i4 1; and; conv.i; call Add(nint); ldobj; pop; ret
        { "native index", [(CilOperation.LoadStaticFieldAddress, Table), Call(Unknown), (CilOperation.LoadInt32, new CilOperand.ConstantI4(1)),
            (CilOperation.BitwiseAnd, None), (CilOperation.ConvertNativeInt, None), Call(AddNativeElements), (CilOperation.LoadObject, Value),
            (CilOperation.Pop, None), (CilOperation.Return, None)],
            [[], [Address], [Address, Integer], [Address, Integer, Integer], [Address, Integer], [Address, Native], [Address], [Integer], []],
            [6] },
        // ldsflda Table; ldc.i4 15; conv.u; call AddByteOffset; ldobj; pop; ret: the data's last byte
        { "byte offset", [(CilOperation.LoadStaticFieldAddress, Table), (CilOperation.LoadInt32, new CilOperand.ConstantI4(15)),
            (CilOperation.ConvertNativeUInt, None), Call(AddBytes), (CilOperation.LoadObject, Value), (CilOperation.Pop, None),
            (CilOperation.Return, None)], [[], [Address], [Address, Integer], [Address, Native], [Address], [Integer], []], [4] },
        // ldsflda Table; ldc.i4 0; call Add; dup; ldobj; pop; ldc.i4 1; call Add; ldobj; pop; ret: entry then entry + 1
        { "dup chain", [(CilOperation.LoadStaticFieldAddress, Table), (CilOperation.LoadInt32, new CilOperand.ConstantI4(0)), Call(AddElements),
            (CilOperation.Duplicate, None), (CilOperation.LoadObject, Value), (CilOperation.Pop, None),
            (CilOperation.LoadInt32, new CilOperand.ConstantI4(1)), Call(AddElements), (CilOperation.LoadObject, Value), (CilOperation.Pop, None),
            (CilOperation.Return, None)],
            [[], [Address], [Address, Integer], [Address], [Address, Address], [Address, Integer], [Address], [Address, Integer], [Address],
                [Integer], []], [4, 8] },
        // ldsflda Table; call As; ldc.i4 1; call Add; ldobj; pop; ret: retyped first
        { "retyped", [(CilOperation.LoadStaticFieldAddress, Table), Call(Retype), (CilOperation.LoadInt32, new CilOperand.ConstantI4(1)),
            Call(AddElements), (CilOperation.LoadObject, Value), (CilOperation.Pop, None), (CilOperation.Return, None)],
            [[], [Address], [Address], [Address, Integer], [Address], [Integer], []], [4] },
        // ldsflda Table; ldc.i4 1; call Add; stloc.0; ldloc.0; ldobj; pop; ret: through a ref local
        { "ref local", [(CilOperation.LoadStaticFieldAddress, Table), (CilOperation.LoadInt32, new CilOperand.ConstantI4(1)), Call(AddElements),
            (CilOperation.StoreLocal, Index(0)), (CilOperation.LoadLocal, Index(0)), (CilOperation.LoadObject, Value), (CilOperation.Pop, None),
            (CilOperation.Return, None)], [[], [Address], [Address, Integer], [Address], [], [Address], [Integer], []], [5] },
    };

    [Theory]
    [MemberData(nameof(TableReads))]
    public void OffsetsWithinAStaticsInitialDataAreProven(
        string shape, (CilOperation, CilOperand)[] code, ImmutableArray<CliValueKind>[] stacks, int[] accesses)
    {
        var plan = Plan(Flow(code, stacks));
        Assert.True(plan.SetEquals(accesses), $"{shape}: proved [{string.Join(", ", plan.Order())}]");
    }

    // An offset that can reach past the data's last byte, go before its start, or is not bounded, and any offset from a
    // static without initial data, proves nothing: one past the end, a negative index, an unknown one, a native index
    // from a long beyond int32 (which wasm32 would truncate), a second offset past what the first left, an index that
    // may be -1, a conversion in another block than the call, an Add whose element size is unknown and a distance
    // between two addresses.
    public static TheoryData<string, (CilOperation, CilOperand)[], ImmutableArray<CliValueKind>[]> TableOverreads() => new()
    {
        // ldsflda Table; ldc.i4 2; call Add; ldobj; pop; ret
        { "one past the end", [(CilOperation.LoadStaticFieldAddress, Table), (CilOperation.LoadInt32, new CilOperand.ConstantI4(2)), Call(AddElements),
            (CilOperation.LoadObject, Value), (CilOperation.Pop, None), (CilOperation.Return, None)],
            [[], [Address], [Address, Integer], [Address], [Integer], []] },
        // ldsflda Table; ldc.i4 -1; call Add; ldobj; pop; ret
        { "negative index", [(CilOperation.LoadStaticFieldAddress, Table), (CilOperation.LoadInt32, new CilOperand.ConstantI4(-1)), Call(AddElements),
            (CilOperation.LoadObject, Value), (CilOperation.Pop, None), (CilOperation.Return, None)],
            [[], [Address], [Address, Integer], [Address], [Integer], []] },
        // ldsflda Table; call Unknown; call Add; ldobj; pop; ret
        { "unknown index", [(CilOperation.LoadStaticFieldAddress, Table), Call(Unknown), Call(AddElements), (CilOperation.LoadObject, Value),
            (CilOperation.Pop, None), (CilOperation.Return, None)], [[], [Address], [Address, Integer], [Address], [Integer], []] },
        // ldsflda Table; ldc.i8 2^32; conv.i; call Add(nint); ldobj; pop; ret
        { "long index", [(CilOperation.LoadStaticFieldAddress, Table), (CilOperation.LoadInt64, new CilOperand.ConstantI8(1L << 32)),
            (CilOperation.ConvertNativeInt, None), Call(AddNativeElements), (CilOperation.LoadObject, Value), (CilOperation.Pop, None),
            (CilOperation.Return, None)], [[], [Address], [Address, Long], [Address, Native], [Address], [Integer], []] },
        // ldsflda Plain; ldc.i4 0; call Add; ldobj; pop; ret
        { "no initial data", [(CilOperation.LoadStaticFieldAddress, Plain), (CilOperation.LoadInt32, new CilOperand.ConstantI4(0)), Call(AddElements),
            (CilOperation.LoadObject, Value), (CilOperation.Pop, None), (CilOperation.Return, None)],
            [[], [Address], [Address, Integer], [Address], [Integer], []] },
        // ldsflda Table; ldc.i4 1; call Add; ldc.i4 1; call Add; ldobj; pop; ret: 8 bytes left, then 8 more
        { "second offset past the end", [(CilOperation.LoadStaticFieldAddress, Table), (CilOperation.LoadInt32, new CilOperand.ConstantI4(1)), Call(AddElements),
            (CilOperation.LoadInt32, new CilOperand.ConstantI4(1)), Call(AddElements), (CilOperation.LoadObject, Value), (CilOperation.Pop, None),
            (CilOperation.Return, None)], [[], [Address], [Address, Integer], [Address], [Address, Integer], [Address], [Integer], []] },
        // ldsflda Table; ldc.i4 0; call Add; ldobj; pop; ret: an Add whose element type is unknown
        { "no element type", [(CilOperation.LoadStaticFieldAddress, Table), (CilOperation.LoadInt32, new CilOperand.ConstantI4(0)), Call(Add),
            (CilOperation.LoadObject, Value), (CilOperation.Pop, None), (CilOperation.Return, None)],
            [[], [Address], [Address, Integer], [Address], [Integer], []] },
        // ldsflda Table; ldsflda Table; call ByteOffset; pop; ret: a distance, not an offset
        { "distance", [(CilOperation.LoadStaticFieldAddress, Table), (CilOperation.LoadStaticFieldAddress, Table), Call(Distance),
            (CilOperation.Pop, None), (CilOperation.Return, None)], [[], [Address], [Address, Address], [Native], []] },
        // ldsflda Table; call Unknown; ldc.i4 1; and; ldc.i4 1; sub; call Add; ldobj; pop; ret: an index from -1 to 0
        { "index from -1", [(CilOperation.LoadStaticFieldAddress, Table), Call(Unknown), (CilOperation.LoadInt32, new CilOperand.ConstantI4(1)),
            (CilOperation.BitwiseAnd, None), (CilOperation.LoadInt32, new CilOperand.ConstantI4(1)), (CilOperation.Subtract, None),
            Call(AddElements), (CilOperation.LoadObject, Value), (CilOperation.Pop, None), (CilOperation.Return, None)],
            [[], [Address], [Address, Integer], [Address, Integer, Integer], [Address, Integer], [Address, Integer, Integer], [Address, Integer],
                [Address], [Integer], []] },
        // ldsflda Table; ldc.i4 100; conv.i; call Unknown; brtrue 8; pop; ldc.i4 0; conv.i; call Add(nint); ldobj; pop; ret:
        // the conversion before the call falls into it, but the branch brings index 100
        { "conversion before a join", [(CilOperation.LoadStaticFieldAddress, Table), (CilOperation.LoadInt32, new CilOperand.ConstantI4(100)),
            (CilOperation.ConvertNativeInt, None), Call(Unknown), (CilOperation.BranchIfTrue, new CilOperand.BranchTarget(8)),
            (CilOperation.Pop, None), (CilOperation.LoadInt32, new CilOperand.ConstantI4(0)), (CilOperation.ConvertNativeInt, None),
            Call(AddNativeElements), (CilOperation.LoadObject, Value), (CilOperation.Pop, None), (CilOperation.Return, None)],
            [[], [Address], [Address, Integer], [Address, Native], [Address, Native, Integer], [Address, Native], [Address],
                [Address, Integer], [Address, Native], [Address], [Integer], []] },
    };

    [Theory]
    [MemberData(nameof(TableOverreads))]
    public void OffsetsThatMayLeaveAStaticsInitialDataProveNothing(
        string shape, (CilOperation, CilOperand)[] code, ImmutableArray<CliValueKind>[] stacks)
    {
        var plan = Plan(Flow(code, stacks));
        Assert.True(plan.IsEmpty, $"{shape}: proved [{string.Join(", ", plan.Order())}]");
    }

    [Fact]
    public void AMethodWithExceptionHandlersProvesAnInstructionsOwnAddress()
    {
        var flow = Flow([(CilOperation.LoadLocalAddress, Index(0)), (CilOperation.LoadObject, Value), (CilOperation.Pop, None),
            (CilOperation.Leave, new CilOperand.BranchTarget(5)), (CilOperation.EndFinally, None), (CilOperation.Return, None)],
            [[], [Address], [Integer], [], [], []],
            regions: [new CilExceptionRegion(CilExceptionRegionKind.Finally, 0, 4, 4, 1, null, null)]);

        Assert.Equal([1], Plan(flow));
    }

    // A dereference proves an argument in the blocks its block dominates, inside a try too, but not in the try's handler,
    // which control enters from wherever the try throws: the handler's first block is a root of the dominance even when
    // a loop in the handler branches back to it.
    [Fact]
    public void AMethodWithExceptionHandlersProvesADereferenceWhereItsBlockDominatesButNotInAHandler()
    {
        // try { 0 ldarg.1; 1 ldobj; 2 pop; 3 ldarg.2; 4 brfalse 8; 5 ldarg.1; 6 ldobj; 7 pop; 8 leave 15 }
        // finally { 9 ldarg.1; 10 ldobj; 11 pop; 12 ldarg.2; 13 brtrue 9; 14 endfinally } 15 ret
        var code = new (CilOperation, CilOperand)[]
        {
            (CilOperation.LoadArgument, Index(1)), (CilOperation.LoadObject, Value), (CilOperation.Pop, None),
            (CilOperation.LoadArgument, Index(2)), (CilOperation.BranchIfFalse, new CilOperand.BranchTarget(8)),
            (CilOperation.LoadArgument, Index(1)), (CilOperation.LoadObject, Value), (CilOperation.Pop, None),
            (CilOperation.Leave, new CilOperand.BranchTarget(15)),
            (CilOperation.LoadArgument, Index(1)), (CilOperation.LoadObject, Value), (CilOperation.Pop, None),
            (CilOperation.LoadArgument, Index(2)), (CilOperation.BranchIfTrue, new CilOperand.BranchTarget(9)),
            (CilOperation.EndFinally, None), (CilOperation.Return, None),
        };
        ImmutableArray<CliValueKind>[] stacks =
        [
            [], [Address], [Integer], [], [Integer], [], [Address], [Integer], [],
            [], [Address], [Integer], [], [Integer], [], [],
        ];

        var plan = Plan(Flow(code, stacks, regions: [new CilExceptionRegion(CilExceptionRegionKind.Finally, 0, 9, 9, 6, null, null)]));

        Assert.DoesNotContain(1, plan);
        Assert.Contains(6, plan);
        Assert.DoesNotContain(10, plan);
    }

    // After a read or write of a primitive at an address completes, the address is in bounds (below the memory's
    // maximum, which stops 64 KiB short of the address space), so the same slots' address 0 to 64 KiB further on is
    // not 0: a run of accesses at ascending offsets needs only its first checked, on wasm32 and wasm64 alike.
    public static TheoryData<(CilOperation, CilOperand)[], ImmutableArray<CliValueKind>[], int[], int> AscendingRuns() => new()
    {
        // ldarg.1; ldobj; pop; ldarg.1; ldc.i4 1; call Unsafe.Add<ulong>(int); ldobj; pop; ret: the element after
        { [(CilOperation.LoadArgument, Index(1)), (CilOperation.LoadObject, Value), (CilOperation.Pop, None),
            (CilOperation.LoadArgument, Index(1)), (CilOperation.LoadInt32, new CilOperand.ConstantI4(1)), Call(AddElements),
            (CilOperation.LoadObject, Value), (CilOperation.Pop, None), (CilOperation.Return, None)],
            [[], [Address], [Integer], [], [Address], [Address, Integer], [Address], [Integer], []], [6], 4 },
        { [(CilOperation.LoadArgument, Index(1)), (CilOperation.LoadObject, Value), (CilOperation.Pop, None),
            (CilOperation.LoadArgument, Index(1)), (CilOperation.LoadInt32, new CilOperand.ConstantI4(1)), Call(AddElements),
            (CilOperation.LoadObject, Value), (CilOperation.Pop, None), (CilOperation.Return, None)],
            [[], [Address], [Integer], [], [Address], [Address, Integer], [Address], [Integer], []], [6], 8 },
        // ldarg.1; ldloc.0; ldc.i4 0; conv.i; add; call Unsafe.Add<ulong>(nint); stobj; ... the same with 1: a native
        // index sum, as Fill's unrolled tail writes
        { [(CilOperation.LoadArgument, Index(1)), (CilOperation.LoadLocal, Index(0)), (CilOperation.LoadInt32, new CilOperand.ConstantI4(0)),
            (CilOperation.ConvertNativeInt, None), (CilOperation.Add, None), Call(AddNativeElements), (CilOperation.LoadArgument, Index(2)),
            (CilOperation.StoreObject, Value),
            (CilOperation.LoadArgument, Index(1)), (CilOperation.LoadLocal, Index(0)), (CilOperation.LoadInt32, new CilOperand.ConstantI4(1)),
            (CilOperation.ConvertNativeInt, None), (CilOperation.Add, None), Call(AddNativeElements), (CilOperation.LoadArgument, Index(2)),
            (CilOperation.StoreObject, Value), (CilOperation.Return, None)],
            [[], [Address], [Address, Native], [Address, Native, Integer], [Address, Native, Native], [Address, Native], [Address],
                [Address, Integer], [],
                [Address], [Address, Native], [Address, Native, Integer], [Address, Native, Native], [Address, Native], [Address],
                [Address, Integer], []], [15], 8 },
        // ldarg.1; ldloc.0; call Unsafe.Add<ulong>(int); ldobj; pop; ldarg.1; ldloc.0; ldc.i4 1; add; call; ldobj; pop;
        // ret: an int32 index sum is the native one on wasm32
        { [(CilOperation.LoadArgument, Index(1)), (CilOperation.LoadLocal, Index(0)), Call(AddElements), (CilOperation.LoadObject, Value),
            (CilOperation.Pop, None), (CilOperation.LoadArgument, Index(1)), (CilOperation.LoadLocal, Index(0)),
            (CilOperation.LoadInt32, new CilOperand.ConstantI4(1)), (CilOperation.Add, None), Call(AddElements), (CilOperation.LoadObject, Value),
            (CilOperation.Pop, None), (CilOperation.Return, None)],
            [[], [Address], [Address, Integer], [Address], [Integer], [], [Address], [Address, Integer], [Address, Integer, Integer],
                [Address, Integer], [Address], [Integer], []], [10], 4 },
        // ldarg.1; ldobj; pop; ldarg.1; call Unsafe.As; ldc.i4 1; call Unsafe.Add<ulong>(int); ldfld; pop; ret: a
        // retyping keeps the address, and a field instruction checks its base
        { [(CilOperation.LoadArgument, Index(1)), (CilOperation.LoadObject, Value), (CilOperation.Pop, None),
            (CilOperation.LoadArgument, Index(1)), Call(Retype), (CilOperation.LoadInt32, new CilOperand.ConstantI4(1)), Call(AddElements),
            (CilOperation.LoadField, Field), (CilOperation.Pop, None), (CilOperation.Return, None)],
            [[], [Address], [Integer], [], [Address], [Address], [Address, Integer], [Address], [Integer], []], [7], 4 },
        // ldarg.1; ldobj; pop; ldarg.1; ldc.i4 8192; call Unsafe.Add<ulong>(int); ldobj: 64 KiB on
        { [(CilOperation.LoadArgument, Index(1)), (CilOperation.LoadObject, Value), (CilOperation.Pop, None),
            (CilOperation.LoadArgument, Index(1)), (CilOperation.LoadInt32, new CilOperand.ConstantI4(8192)), Call(AddElements),
            (CilOperation.LoadObject, Value), (CilOperation.Pop, None), (CilOperation.Return, None)],
            [[], [Address], [Integer], [], [Address], [Address, Integer], [Address], [Integer], []], [6], 4 },
        // ldarg.1; ldobj; pop; ldarg.1; ldc.i4 65536; conv.i; call Unsafe.AddByteOffset; ldobj: 64 KiB on
        { [(CilOperation.LoadArgument, Index(1)), (CilOperation.LoadObject, Value), (CilOperation.Pop, None),
            (CilOperation.LoadArgument, Index(1)), (CilOperation.LoadInt32, new CilOperand.ConstantI4(65_536)),
            (CilOperation.ConvertNativeInt, None), Call(AddBytes), (CilOperation.LoadObject, Value), (CilOperation.Pop, None),
            (CilOperation.Return, None)],
            [[], [Address], [Integer], [], [Address], [Address, Integer], [Address, Native], [Address], [Integer], []], [7], 8 },
        // ldarg.1; ldc.i4 1; call Unsafe.Add<ulong>(int); dup; ldobj; pop; ldobj; pop; ret: the same address again
        { [(CilOperation.LoadArgument, Index(1)), (CilOperation.LoadInt32, new CilOperand.ConstantI4(1)), Call(AddElements),
            (CilOperation.Duplicate, None), (CilOperation.LoadObject, Value), (CilOperation.Pop, None), (CilOperation.LoadObject, Value),
            (CilOperation.Pop, None), (CilOperation.Return, None)],
            [[], [Address], [Address, Integer], [Address], [Address, Address], [Address, Integer], [Address], [Integer], []], [6], 4 },
    };

    [Theory]
    [MemberData(nameof(AscendingRuns))]
    public void AccessesAtAscendingOffsetsAfterAnAccessAreProven(
        (CilOperation, CilOperand)[] code, ImmutableArray<CliValueKind>[] stacks, int[] proven, int nativeIntegerSize) =>
        Assert.Equal(proven.ToImmutableHashSet(), Plan(Flow(code, stacks), nativeIntegerSize));

    // Each of these could be 0 where the first access succeeded: an address below it (the first one 8 bytes in, then the
    // base, which is 0 where the base is -8), one more than 64 KiB above it, an int32 index sum on wasm64 (it wraps
    // before its sign extension: byte elements at 2^31 with index int.MaxValue, the next one is at 0), slots stored
    // between, and accesses that show nothing about their address: unaligned, ldflda, a field's, a struct's.
    public static TheoryData<(CilOperation, CilOperand)[], ImmutableArray<CliValueKind>[], int> Unproven() => new()
    {
        // ldarg.1; ldc.i4 1; call Unsafe.Add<ulong>(int); ldobj; pop; ldarg.1; ldobj; pop; ret
        { [(CilOperation.LoadArgument, Index(1)), (CilOperation.LoadInt32, new CilOperand.ConstantI4(1)), Call(AddElements),
            (CilOperation.LoadObject, Value), (CilOperation.Pop, None), (CilOperation.LoadArgument, Index(1)), (CilOperation.LoadObject, Value),
            (CilOperation.Pop, None), (CilOperation.Return, None)],
            [[], [Address], [Address, Integer], [Address], [Integer], [], [Address], [Integer], []], 4 },
        // ldarg.1; ldobj; pop; ldarg.1; ldc.i4 8193; call Unsafe.Add<ulong>(int); ldobj: 64 KiB and 8 bytes on
        { [(CilOperation.LoadArgument, Index(1)), (CilOperation.LoadObject, Value), (CilOperation.Pop, None),
            (CilOperation.LoadArgument, Index(1)), (CilOperation.LoadInt32, new CilOperand.ConstantI4(8193)), Call(AddElements),
            (CilOperation.LoadObject, Value), (CilOperation.Pop, None), (CilOperation.Return, None)],
            [[], [Address], [Integer], [], [Address], [Address, Integer], [Address], [Integer], []], 8 },
        // ldarg.1; ldobj; pop; ldarg.1; ldc.i4 int.MinValue; conv.u; call Unsafe.AddByteOffset; ldobj: 2^31 bytes on
        // wasm64, 2^31 below on wasm32
        { [(CilOperation.LoadArgument, Index(1)), (CilOperation.LoadObject, Value), (CilOperation.Pop, None),
            (CilOperation.LoadArgument, Index(1)), (CilOperation.LoadInt32, new CilOperand.ConstantI4(int.MinValue)),
            (CilOperation.ConvertNativeUInt, None), Call(AddBytes), (CilOperation.LoadObject, Value), (CilOperation.Pop, None),
            (CilOperation.Return, None)],
            [[], [Address], [Integer], [], [Address], [Address, Integer], [Address, Native], [Address], [Integer], []], 8 },
        { [(CilOperation.LoadArgument, Index(1)), (CilOperation.LoadObject, Value), (CilOperation.Pop, None),
            (CilOperation.LoadArgument, Index(1)), (CilOperation.LoadInt32, new CilOperand.ConstantI4(int.MinValue)),
            (CilOperation.ConvertNativeUInt, None), Call(AddBytes), (CilOperation.LoadObject, Value), (CilOperation.Pop, None),
            (CilOperation.Return, None)],
            [[], [Address], [Integer], [], [Address], [Address, Integer], [Address, Native], [Address], [Integer], []], 4 },
        // the int32 index sum on wasm64
        { [(CilOperation.LoadArgument, Index(1)), (CilOperation.LoadLocal, Index(0)), Call(AddElements), (CilOperation.LoadObject, Value),
            (CilOperation.Pop, None), (CilOperation.LoadArgument, Index(1)), (CilOperation.LoadLocal, Index(0)),
            (CilOperation.LoadInt32, new CilOperand.ConstantI4(1)), (CilOperation.Add, None), Call(AddElements), (CilOperation.LoadObject, Value),
            (CilOperation.Pop, None), (CilOperation.Return, None)],
            [[], [Address], [Address, Integer], [Address], [Integer], [], [Address], [Address, Integer], [Address, Integer, Integer],
                [Address, Integer], [Address], [Integer], []], 8 },
        // the int32 index sum passed for Unsafe.Add<ulong>(nint) without a conv.i, which the call widens, on wasm64
        { [(CilOperation.LoadArgument, Index(1)), (CilOperation.LoadLocal, Index(0)), Call(AddElements), (CilOperation.LoadObject, Value),
            (CilOperation.Pop, None), (CilOperation.LoadArgument, Index(1)), (CilOperation.LoadLocal, Index(0)),
            (CilOperation.LoadInt32, new CilOperand.ConstantI4(1)), (CilOperation.Add, None), Call(AddNativeElements),
            (CilOperation.LoadObject, Value), (CilOperation.Pop, None), (CilOperation.Return, None)],
            [[], [Address], [Address, Integer], [Address], [Integer], [], [Address], [Address, Integer], [Address, Integer, Integer],
                [Address, Integer], [Address], [Integer], []], 8 },
        // ... with ldarg.2; stloc.0 between: the index stored
        { [(CilOperation.LoadArgument, Index(1)), (CilOperation.LoadLocal, Index(0)), Call(AddElements), (CilOperation.LoadObject, Value),
            (CilOperation.Pop, None), (CilOperation.LoadArgument, Index(2)), (CilOperation.StoreLocal, Index(0)),
            (CilOperation.LoadArgument, Index(1)), (CilOperation.LoadLocal, Index(0)),
            (CilOperation.LoadInt32, new CilOperand.ConstantI4(1)), (CilOperation.Add, None), Call(AddElements), (CilOperation.LoadObject, Value),
            (CilOperation.Pop, None), (CilOperation.Return, None)],
            [[], [Address], [Address, Integer], [Address], [Integer], [], [Integer], [], [Address], [Address, Integer], [Address, Integer, Integer],
                [Address, Integer], [Address], [Integer], []], 4 },
        // ldarg.1; ldobj; pop; ldarg.3; starg.1; ldarg.1; ldc.i4 1; call; ldobj; pop; ret: the base stored
        { [(CilOperation.LoadArgument, Index(1)), (CilOperation.LoadObject, Value), (CilOperation.Pop, None),
            (CilOperation.LoadArgument, Index(3)), (CilOperation.StoreArgument, Index(1)),
            (CilOperation.LoadArgument, Index(1)), (CilOperation.LoadInt32, new CilOperand.ConstantI4(1)), Call(AddElements),
            (CilOperation.LoadObject, Value), (CilOperation.Pop, None), (CilOperation.Return, None)],
            [[], [Address], [Integer], [], [Address], [], [Address], [Address, Integer], [Address], [Integer], []], 4 },
        // ldarg.1; ldc.i4 1; call; ldarg.3; starg.1; ldarg.1; ldobj; pop; ldobj; pop; ret: an address computed before the
        // base was stored, accessed after an access through the new base
        { [(CilOperation.LoadArgument, Index(1)), (CilOperation.LoadInt32, new CilOperand.ConstantI4(1)), Call(AddElements),
            (CilOperation.LoadArgument, Index(3)), (CilOperation.StoreArgument, Index(1)),
            (CilOperation.LoadArgument, Index(1)), (CilOperation.LoadObject, Value), (CilOperation.Pop, None),
            (CilOperation.LoadObject, Value), (CilOperation.Pop, None), (CilOperation.Return, None)],
            [[], [Address], [Address, Integer], [Address], [Address, Address], [Address], [Address, Address], [Address, Integer], [Address],
                [Integer], []], 4 },
        // ldarg.1; unaligned. 1; ldobj; pop; ldarg.1; ldc.i4 1; call; ldobj; pop; ret
        { [(CilOperation.LoadArgument, Index(1)), (CilOperation.Unaligned, Index(1)), (CilOperation.LoadObject, Value), (CilOperation.Pop, None),
            (CilOperation.LoadArgument, Index(1)), (CilOperation.LoadInt32, new CilOperand.ConstantI4(1)), Call(AddElements),
            (CilOperation.LoadObject, Value), (CilOperation.Pop, None), (CilOperation.Return, None)],
            [[], [Address], [Address], [Integer], [], [Address], [Address, Integer], [Address], [Integer], []], 4 },
        // ldarg.1; ldflda; pop; ldarg.1; ldc.i4 1; call; ldobj; pop; ret
        { [(CilOperation.LoadArgument, Index(1)), (CilOperation.LoadFieldAddress, Field), (CilOperation.Pop, None),
            (CilOperation.LoadArgument, Index(1)), (CilOperation.LoadInt32, new CilOperand.ConstantI4(1)), Call(AddElements),
            (CilOperation.LoadObject, Value), (CilOperation.Pop, None), (CilOperation.Return, None)],
            [[], [Address], [Address], [], [Address], [Address, Integer], [Address], [Integer], []], 4 },
        // ldarg.1; ldfld; pop; ldarg.1; ldc.i4 1; call; ldobj; pop; ret
        { [(CilOperation.LoadArgument, Index(1)), (CilOperation.LoadField, Field), (CilOperation.Pop, None),
            (CilOperation.LoadArgument, Index(1)), (CilOperation.LoadInt32, new CilOperand.ConstantI4(1)), Call(AddElements),
            (CilOperation.LoadObject, Value), (CilOperation.Pop, None), (CilOperation.Return, None)],
            [[], [Address], [Integer], [], [Address], [Address, Integer], [Address], [Integer], []], 4 },
        // ldarg.1; ldobj Pair; pop; ldarg.1; ldc.i4 1; call; ldobj; pop; ret: a struct's read
        { [(CilOperation.LoadArgument, Index(1)), (CilOperation.LoadObject, new CilOperand.TypeIdentity(Pair)), (CilOperation.Pop, None),
            (CilOperation.LoadArgument, Index(1)), (CilOperation.LoadInt32, new CilOperand.ConstantI4(1)), Call(AddElements),
            (CilOperation.LoadObject, Value), (CilOperation.Pop, None), (CilOperation.Return, None)],
            [[], [Address], [CliValueKind.ValueType], [], [Address], [Address, Integer], [Address], [Integer], []], 4 },
        // ldarga.1; pop; ldarg.1; ldobj; pop; ldarg.1; ldc.i4 1; call; ldobj; pop; ret: an argument whose address is taken
        { [(CilOperation.LoadArgumentAddress, Index(1)), (CilOperation.Pop, None),
            (CilOperation.LoadArgument, Index(1)), (CilOperation.LoadObject, Value), (CilOperation.Pop, None),
            (CilOperation.LoadArgument, Index(1)), (CilOperation.LoadInt32, new CilOperand.ConstantI4(1)), Call(AddElements),
            (CilOperation.LoadObject, Value), (CilOperation.Pop, None), (CilOperation.Return, None)],
            [[], [Address], [], [Address], [Integer], [], [Address], [Address, Integer], [Address], [Integer], []], 4 },
    };

    [Theory]
    [MemberData(nameof(Unproven))]
    public void AccessesThatMayBeAtAddressZeroAfterAnAccessStayChecked(
        (CilOperation, CilOperand)[] code, ImmutableArray<CliValueKind>[] stacks, int nativeIntegerSize) =>
        Assert.Empty(Plan(Flow(code, stacks), nativeIntegerSize));

    [Fact]
    public void RejectsMissingDependenciesAndInput()
    {
        var calls = new Calls();
        var dominance = new ControlFlowDominanceAnalyzer(new DominatorTreeBuilder());
        var effects = new StackEffectResolver(calls);
        var intrinsics = new Intrinsics();
        var ranges = new IntegerRangeAnalysis(effects, NoDeclaredValueRanges.Instance);
        var bounds = new ArrayIndexBoundsAnalysis(effects);
        Assert.Throws<ArgumentNullException>(() => new ByRefNullCheckPlanner(null!, effects, calls, intrinsics, ranges, bounds, 4));
        Assert.Throws<ArgumentNullException>(() => new ByRefNullCheckPlanner(dominance, null!, calls, intrinsics, ranges, bounds, 4));
        Assert.Throws<ArgumentNullException>(() => new ByRefNullCheckPlanner(dominance, effects, null!, intrinsics, ranges, bounds, 4));
        Assert.Throws<ArgumentNullException>(() => new ByRefNullCheckPlanner(dominance, effects, calls, null!, ranges, bounds, 4));
        Assert.Throws<ArgumentNullException>(() => new ByRefNullCheckPlanner(dominance, effects, calls, intrinsics, null!, bounds, 4));
        Assert.Throws<ArgumentNullException>(() => new ByRefNullCheckPlanner(dominance, effects, calls, intrinsics, ranges, null!, 4));
        Assert.Throws<ArgumentOutOfRangeException>(() => new ByRefNullCheckPlanner(dominance, effects, calls, intrinsics, ranges, bounds, 2));
        Assert.Throws<ArgumentNullException>(() => Planner().Plan(null!));
    }

    private static CilOperand.Index Index(int value) => new(value);

    private static (CilOperation, CilOperand) Call(MethodInstanceModel method) => (CilOperation.Call, new CilOperand.MethodInstance(method));

    private static CilOperand.FieldInstance StaticData(int length)
    {
        var field = new FieldDefinitionModel(new EntityKey(Assembly, 0x04000002 + length), new EntityKey(Assembly, 0x02000001), "Table",
            CliValueKind.ValueType, IsStatic: true)
        {
            InitialData = [.. new byte[length]],
        };
        return new(new FieldInstanceModel(field, Pair, Pair));
    }

    private static MethodInstanceModel Generic(
        int token, string name, CliTypeIdentity argument, CliValueKind returns, params CliValueKind[] parameters)
    {
        var signature = MethodSignatureModel.Create(returns, parameters);
        return new(new MethodDefinitionModel(new EntityKey(Assembly, token), new EntityKey(Assembly, 0x02000001), name,
            true, signature, 1), Pair, [argument], signature);
    }

    private static MethodInstanceModel Method(int token, string name, CliValueKind returns, params CliValueKind[] parameters)
    {
        var signature = MethodSignatureModel.Create(returns, parameters);
        return new(new MethodDefinitionModel(new EntityKey(Assembly, token), new EntityKey(Assembly, 0x02000001), name,
            true, signature, 1), Pair, [], signature);
    }

    // A local's address waits on the stack across a branch whose fall-through arm ends in one instruction before the
    // join. A nop carries the address on, so the join's read is proven; a call the resolver cannot name ends what that
    // arm's tracked stack knows, so the join starts not knowing the address.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AnArmWhoseStackIsLostLeavesTheJoinUnknown(bool resolved)
    {
        var flow = Flow(
            [(CilOperation.LoadLocalAddress, Index(0)), (CilOperation.LoadArgument, Index(1)), (CilOperation.BranchIfFalse, new CilOperand.BranchTarget(4)),
                resolved ? (CilOperation.Nop, None) : (CilOperation.Call, Index(0)), (CilOperation.LoadObject, Value), (CilOperation.Pop, None),
                (CilOperation.Return, None)],
            [[], [Address], [Address, Integer], [Address], [Address], [Integer], []]);

        Assert.Equal(resolved, Plan(flow).Contains(4));
    }

    // A local's address waits on the stack through a block that reads it and then branches back to its own start or on.
    // Branching on, the block's one predecessor carries the address in; branching back, the block is its own predecessor,
    // not planned when it starts, so it starts not knowing the address.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ABlockEnteredByABackEdgeStartsNotKnowingItsStack(bool loops)
    {
        var flow = Flow(
            [(CilOperation.LoadLocalAddress, Index(0)), (CilOperation.Duplicate, None), (CilOperation.LoadObject, Value), (CilOperation.Pop, None),
                (CilOperation.LoadArgument, Index(1)), (CilOperation.BranchIfTrue, new CilOperand.BranchTarget(loops ? 1 : 6)),
                (CilOperation.Pop, None), (CilOperation.Return, None)],
            [[], [Address], [Address, Address], [Address, Integer], [Address], [Address, Integer], [Address], []]);

        Assert.Equal(!loops, Plan(flow).Contains(2));
    }

    // Local 1 holds a local's address from the entry block and again from one arm of a branch, so the join reads a
    // non-null address on every path: the entry block's store dominates it and every store is of a non-null address. An
    // argument's value stored on the arm instead may be null.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void EveryStoreNonNullAndOneDominatingProvesTheSlot(bool secondNonNull)
    {
        var flow = Flow(
            [(CilOperation.LoadLocalAddress, Index(0)), (CilOperation.StoreLocal, Index(1)), (CilOperation.LoadArgument, Index(2)),
                (CilOperation.BranchIfFalse, new CilOperand.BranchTarget(6)),
                secondNonNull ? (CilOperation.LoadLocalAddress, Index(0)) : (CilOperation.LoadArgument, Index(0)), (CilOperation.StoreLocal, Index(1)),
                (CilOperation.LoadLocal, Index(1)), (CilOperation.LoadObject, Value), (CilOperation.Pop, None), (CilOperation.Return, None)],
            [[], [Address], [], [Integer], [], [Address], [], [Address], [Integer], []]);

        Assert.Equal(secondNonNull, Plan(flow).Contains(7));
    }

    // Only reachable code counts: a store of a maybe-null address, or a taken address, in a block nothing enters (the
    // original a twinned loop leaves behind) does not stop local 1's one live non-null store proving the read after it.
    [Theory]
    [InlineData("a dead store", true)]
    [InlineData("a live store", false)]
    [InlineData("a dead address", true)]
    [InlineData("a live address", false)]
    public void UnreachableCodeNeitherStoresNorExposesASlot(string shape, bool proven)
    {
        var live = shape.StartsWith("a live", StringComparison.Ordinal);
        var store = shape.EndsWith("store", StringComparison.Ordinal);
        var flow = Flow(
            [(CilOperation.LoadLocalAddress, Index(0)), (CilOperation.StoreLocal, Index(1)), (CilOperation.LoadArgument, Index(2)),
                live ? (CilOperation.BranchIfFalse, new CilOperand.BranchTarget(6)) : (CilOperation.Branch, new CilOperand.BranchTarget(6)),
                store ? (CilOperation.LoadArgument, Index(0)) : (CilOperation.LoadLocalAddress, Index(1)),
                store ? (CilOperation.StoreLocal, Index(1)) : (CilOperation.Pop, None),
                (CilOperation.LoadLocal, Index(1)), (CilOperation.LoadObject, Value), (CilOperation.Pop, None), (CilOperation.Return, None)],
            [[], [Address], [], live ? [Integer] : [Integer], [], [Address], [], [Address], [Integer], []]);

        Assert.Equal(proven, Plan(flow).Contains(7));
    }

    // A finally runs between the try's leave and its target, so what it does to local 1 reaches the read after the try
    // although the leave's edge skips it: a store of argument 0's maybe-null address there, or the local's address
    // taken there, keeps the read's check; a store of a local's address, or nothing, leaves the entry block's store
    // proving it. A live try's handlers are reachable, so their stores and taken addresses count.
    [Theory]
    [InlineData("a maybe-null store", false)]
    [InlineData("a taken address", false)]
    [InlineData("a non-null store", true)]
    [InlineData("nothing", true)]
    public void AFinallysStoresAndTakenAddressesCount(string shape, bool proven)
    {
        // 0 ldloca.0; 1 stloc.1; try { 2 nop; 3 leave 7 } finally { 4, 5 (the shape); 6 endfinally } 7 ldloc.1; 8 ldobj;
        // 9 pop; 10 ret
        (CilOperation, CilOperand)[] handler = shape switch
        {
            "a maybe-null store" => [(CilOperation.LoadArgument, Index(0)), (CilOperation.StoreLocal, Index(1))],
            "a taken address" => [(CilOperation.LoadLocalAddress, Index(1)), (CilOperation.Pop, None)],
            "a non-null store" => [(CilOperation.LoadLocalAddress, Index(0)), (CilOperation.StoreLocal, Index(1))],
            _ => [(CilOperation.Nop, None), (CilOperation.Nop, None)],
        };
        var flow = Flow(
            [(CilOperation.LoadLocalAddress, Index(0)), (CilOperation.StoreLocal, Index(1)), (CilOperation.Nop, None),
                (CilOperation.Leave, new CilOperand.BranchTarget(7)), .. handler, (CilOperation.EndFinally, None),
                (CilOperation.LoadLocal, Index(1)), (CilOperation.LoadObject, Value), (CilOperation.Pop, None), (CilOperation.Return, None)],
            [[], [Address], [], [], [], shape == "nothing" ? [] : [Address], [], [], [Address], [Integer], []],
            regions: [new CilExceptionRegion(CilExceptionRegionKind.Finally, 2, 2, 4, 3, null, null)]);

        Assert.Equal(proven, Plan(flow).Contains(8));
    }

    // Argument 1's address is read in the entry block and the argument is later stored a local's address on one arm, so
    // the join reads a non-null address: the read dominates the join and every store is non-null. Stored a maybe-null
    // argument instead, the join's read keeps its check. An argument no caller passes null starts the method as if the
    // entry block had read it, with the read (which its record proves) or without.
    [Theory]
    [InlineData(true, true, false)]
    [InlineData(false, true, false)]
    [InlineData(true, true, true)]
    [InlineData(false, true, true)]
    [InlineData(true, false, true)]
    [InlineData(false, false, true)]
    [InlineData(true, false, false)]
    public void ADominatingReadProvesASlotWhoseStoresAreNonNull(bool storeNonNull, bool entryRead, bool recorded)
    {
        var flow = Flow(
            [entryRead ? (CilOperation.LoadArgument, Index(1)) : (CilOperation.Nop, None), entryRead ? (CilOperation.LoadObject, Value) : (CilOperation.Nop, None),
                entryRead ? (CilOperation.Pop, None) : (CilOperation.Nop, None), (CilOperation.LoadArgument, Index(2)),
                (CilOperation.BranchIfFalse, new CilOperand.BranchTarget(7)),
                storeNonNull ? (CilOperation.LoadLocalAddress, Index(0)) : (CilOperation.LoadArgument, Index(0)), (CilOperation.StoreArgument, Index(1)),
                (CilOperation.LoadArgument, Index(1)), (CilOperation.LoadObject, Value), (CilOperation.Pop, None), (CilOperation.Return, None)],
            [[], entryRead ? [Address] : [], entryRead ? [Integer] : [], [], [Integer], [], [Address], [], [Address], [Integer], []],
            nonNullArguments: recorded ? [1] : []);

        var plan = Plan(flow);

        Assert.Equal(storeNonNull && (entryRead || recorded), plan.Contains(8));
        Assert.Equal(entryRead && recorded, plan.Contains(1));
    }

    private static ImmutableHashSet<int> Plan(ValidatedControlFlowGraph flow, int nativeIntegerSize = 4) =>
        Planner(nativeIntegerSize).Plan(flow);

    private static ByRefNullCheckPlanner Planner(int nativeIntegerSize = 4)
    {
        var calls = new Calls();
        return new(new ControlFlowDominanceAnalyzer(new DominatorTreeBuilder()), new StackEffectResolver(calls), calls, new Intrinsics(),
            new IntegerRangeAnalysis(new StackEffectResolver(calls), NoDeclaredValueRanges.Instance),
            new ArrayIndexBoundsAnalysis(new StackEffectResolver(calls)), nativeIntegerSize);
    }

    private static ValidatedControlFlowGraph Flow(
        (CilOperation Operation, CilOperand Operand)[] code,
        ImmutableArray<CliValueKind>[] stacks,
        int? omitted = null,
        ImmutableArray<CilExceptionRegion> regions = default,
        ImmutableHashSet<int>? nonNullArguments = null)
    {
        var body = new CilMethodBody(Owner.Definition, 4, [Address, Integer],
            [.. code.Select((instruction, offset) => new CilInstruction(offset, offset + 1, instruction.Operation, instruction.Operand))])
        {
            MethodInstance = Owner,
            ExceptionRegions = regions.IsDefault ? [] : regions,
            NonNullArguments = nonNullArguments ?? [],
        };
        var graph = new ControlFlowGraphBuilderFactory().Create().Build(body);
        return new ValidatedControlFlowGraph(graph,
            graph.Blocks.ToImmutableDictionary(block => block.Index, _ => ImmutableArray<CliValueKind>.Empty),
            stacks.Select((stack, offset) => (stack, offset)).Where(entry => entry.offset != omitted)
                .ToImmutableDictionary(entry => entry.offset, entry => entry.stack));
    }

    // Resolves each method operand to its method instance.
    private sealed class Calls : ICalledMethodResolver
    {
        public MethodInstanceModel? Resolve(CilInstruction instruction) =>
            instruction.Operation is CilOperation.Call or CilOperation.CallVirtual or CilOperation.NewObject
                ? (instruction.Operand as CilOperand.MethodInstance)?.Value
                : null;
    }

    // Unsafe.Add, AddByteOffset, As and ByteOffset and MemoryMarshal.GetArrayDataReference; Read and Unknown are
    // ordinary methods.
    private sealed class Intrinsics : IRuntimeIntrinsicRegistry
    {
        public bool TryGetIntrinsic(EntityKey method, out RuntimeIntrinsic intrinsic)
        {
            RuntimeIntrinsic? known = method == Add.Definition.Key || method == AddElements.Definition.Key ||
                method == AddNativeElements.Definition.Key ? RuntimeIntrinsic.UnsafeAdd
                : method == AddBytes.Definition.Key ? RuntimeIntrinsic.UnsafeAddByteOffset
                : method == Retype.Definition.Key ? RuntimeIntrinsic.UnsafeAs
                : method == Distance.Definition.Key ? RuntimeIntrinsic.UnsafeByteOffset
                : method == DataReference.Definition.Key ? RuntimeIntrinsic.GetArrayDataReference
                : null;
            intrinsic = known.GetValueOrDefault();
            return known is not null;
        }
    }
}
