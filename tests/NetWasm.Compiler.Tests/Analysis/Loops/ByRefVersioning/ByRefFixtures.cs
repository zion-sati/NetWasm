// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis.Loops;
using NetWasm.Compiler.Analysis.Loops.ByRefVersioning;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Loops.ByRefVersioning;

// A counted loop over a reference, and the parts of its versioning: for (i = 0; i < count; i++) sum ^= Unsafe.Add(ref
// first, i), with i in local 0, sum in local 1, first argument 0 and count argument 1.
internal static class ByRefFixtures
{
    public static readonly AssemblyIdentity Assembly = new("ByRefVersioningUnitTests");
    public static readonly CliTypeIdentity Integer = CliTypeIdentity.Primitive("i4", CliValueKind.I4);
    public static readonly CliTypeIdentity Reference = CliTypeIdentity.ManagedByReference(Integer);
    public static readonly MethodInstanceModel Add = Method(0x06000001, "Add", [Reference, Integer]);
    public static readonly MethodInstanceModel AddNative = Method(0x06000001, "Add", [Reference, CliTypeIdentity.Primitive("i", CliValueKind.NativeInt)]);
    public static readonly MethodInstanceModel AddPointer = Method(0x06000001, "Add", [Integer, Integer]);
    public static readonly MethodInstanceModel NonZero = Method(0x06000002, "NonZeroAddress", [Reference]);
    public static readonly MethodInstanceModel Other = Method(0x06000003, "Other", [Reference]);
    public static readonly MethodDefinitionModel Owner =
        new(new(Assembly, 0x06000010), new(Assembly, 0x02000001), "Run", true, new MethodSignatureModel(Integer, [Reference, Integer]), 2);

    public static CilInstruction I(CilOperation operation) => new(0, 1, operation, new CilOperand.None());

    public static CilInstruction I(CilOperation operation, int operand) => new(0, 1, operation,
        operation == CilOperation.LoadInt32 ? new CilOperand.ConstantI4(operand) : new CilOperand.Index(operand));

    public static CilInstruction Call(MethodInstanceModel method) => new(0, 1, CilOperation.Call, new CilOperand.MethodInstance(method));

    public static CilInstruction Jump(CilOperation operation, int offset) => new(0, 1, operation, new CilOperand.BranchTarget(offset));

    // Instructions at offsets equal to their index.
    public static ImmutableArray<CilInstruction> Numbered(params CilInstruction[] code) =>
        [.. code.Select(static (instruction, index) => instruction with { Offset = index, NextOffset = index + 1 })];

    public static CilMethodBody Body(ImmutableArray<CilInstruction> code, params CliValueKind[] locals) =>
        new(Owner, 4, [.. locals.Length == 0 ? [CliValueKind.I4, CliValueKind.I4] : locals], code)
        {
            LocalSignatureTypes = [.. Enumerable.Repeat(Integer, locals.Length == 0 ? 2 : locals.Length)],
        };

    public static Dictionary<int, int> Indices(CilMethodBody body) =>
        Enumerable.Range(0, body.Instructions.Length).ToDictionary(index => body.Instructions[index].Offset);

    public static HashSet<int> Targets(CilMethodBody body) =>
        [.. body.Instructions.Select(static instruction => instruction.Operand).OfType<CilOperand.BranchTarget>().Select(static target => target.Offset)];

    public static (int Target, int Source)[] Branches(CilMethodBody body)
    {
        var indices = Indices(body);
        return [.. Enumerable.Range(0, body.Instructions.Length)
            .Where(index => body.Instructions[index].Operand is CilOperand.BranchTarget)
            .Select(index => (Target: indices[((CilOperand.BranchTarget)body.Instructions[index].Operand).Offset], Source: index))
            .OrderBy(static branch => branch.Target)];
    }

    // Loop(): 0 ldc 0, 1 stloc i, 2 br 15, 3 nop, 4 ldloc sum, 5 ldarg first, 6 ldloc i, 7 call Add, 8 ldobj, 9 xor,
    // 10 stloc sum, 11 ldloc i, 12 ldc 1, 13 add, 14 stloc i, 15 ldloc i, 16 ldarg count, 17 blt 3, 18 ldloc sum, 19 ret.
    // `read` replaces instructions 5 to 7, the ones that push the read's address.
    public static ImmutableArray<CilInstruction> Loop(params CilInstruction[] read)
    {
        var body = read.Length == 0
            ? [I(CilOperation.LoadArgument, 0), I(CilOperation.LoadLocal, 0), Call(Add)]
            : read;
        var condition = 3 + 2 + body.Length + 3 + 4;
        return Numbered([
            I(CilOperation.LoadInt32, 0), I(CilOperation.StoreLocal, 0), Jump(CilOperation.Branch, condition),
            I(CilOperation.Nop), I(CilOperation.LoadLocal, 1), .. body,
            new CilInstruction(0, 1, CilOperation.LoadObject, new CilOperand.TypeIdentity(Integer)),
            I(CilOperation.BitwiseXor), I(CilOperation.StoreLocal, 1),
            I(CilOperation.LoadLocal, 0), I(CilOperation.LoadInt32, 1), I(CilOperation.Add), I(CilOperation.StoreLocal, 0),
            I(CilOperation.LoadLocal, 0), I(CilOperation.LoadArgument, 1), Jump(CilOperation.BranchIfLessThanSigned, 3),
            I(CilOperation.LoadLocal, 1), I(CilOperation.Return)]);
    }

    // What the condition reader proves of Loop(): head 3, the reads from the head to the update, i from 0 to count - 1.
    public static ByRefLoopCondition Counted(ImmutableArray<CilInstruction> code)
    {
        var condition = ((CilOperand.BranchTarget)code[2].Operand).Offset;
        return new(0, condition - 4, condition - 1, 3, condition - 4,
            [I(CilOperation.LoadArgument, 1)],
            [I(CilOperation.LoadLocal, 0)], 0,
            [I(CilOperation.LoadArgument, 1)], -1,
            []);
    }

    private static MethodInstanceModel Method(int token, string name, CliTypeIdentity[] parameters)
    {
        var signature = new MethodSignatureModel(Reference, [.. parameters]);
        var definition = new MethodDefinitionModel(new(Assembly, token), new(Assembly, 0x02000002), name, true, signature, 1);
        return new(definition, CliTypeIdentity.Named(Assembly, "System.Runtime.CompilerServices", "Unsafe", isValueType: false),
            [Integer], signature);
    }

    public sealed class Intrinsics : IRuntimeIntrinsicRegistry
    {
        public bool TryGetIntrinsic(EntityKey method, out RuntimeIntrinsic intrinsic)
        {
            intrinsic = method.MetadataToken switch
            {
                0x06000001 => RuntimeIntrinsic.UnsafeAdd,
                0x06000002 => RuntimeIntrinsic.NonZeroAddress,
                _ => default,
            };
            return method.MetadataToken is 0x06000001 or 0x06000002;
        }
    }

    public sealed class Methods : IVectorLoopMethodResolver
    {
        public MethodInstanceModel Resolve(VectorLoopMethod method, CliTypeIdentity lane) => NonZero;
    }

    public sealed class Fallbacks(params CilInstruction[] instructions) : ILoopVersionFallback
    {
        public List<(int Jump, int[] Entries)> Asked { get; } = [];

        public ImmutableArray<CilInstruction> Fallback(CilMethodBody body, int jump, IReadOnlyList<int> entries)
        {
            Asked.Add((jump, [.. entries]));
            return [.. instructions];
        }
    }
}
