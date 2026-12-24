// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Loops.IdempotentLoops;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Loops.IdempotentLoops;

// The bodies the idempotent loops' actors read: a counter in local 0, blocks in locals 1 and 2, a native int in local 3,
// an int in local 4 and an object in local 5.
internal static class IdempotentLoopFixture
{
    private static readonly AssemblyIdentity Assembly = new("fixture");
    private static readonly EntityKey Owner = new(Assembly, 0x02000001);
    private static readonly CliTypeIdentity Int32 = CliTypeIdentity.Primitive("i4", CliValueKind.I4);
    private static readonly CliTypeIdentity Block = CliTypeIdentity.Named(Assembly, "Fixture", "Block", isValueType: true);

    private static readonly ImmutableArray<CliTypeIdentity> Locals =
    [
        Int32, Block, Block, CliTypeIdentity.Primitive("nativeint", CliValueKind.NativeInt), Int32,
        CliTypeIdentity.Named(Assembly, "System", "Object", isValueType: false),
    ];

    public static CilMethodBody Body(Func<CilBuilder, CilBuilder> write) => Body(write(new CilBuilder()).Build());

    public static CilMethodBody Body(ImmutableArray<CilInstruction> instructions)
    {
        var method = new MethodDefinitionModel(new(Assembly, 0x06000001), Owner, "Run", true,
            MethodSignatureModel.Create(CliValueKind.Void, CliValueKind.NativeInt), 1);
        return new(method, 8, [.. Locals.Select(local => local.StackKind)], instructions) { LocalSignatureTypes = Locals };
    }

    // `for (local 0 = 0; local 0 < 10; local 0++) body`, whose entry jump is instruction 2.
    public static (CilMethodBody Body, ConstantCountedLoop Loop) Counted(Func<CilBuilder, CilBuilder> write)
    {
        var body = Body(code => code.Loop(0, write).Return());
        var condition = body.Instructions.Length - 4;
        return (body, new(2, condition - 4, condition, 0));
    }

    // The body's producers, each instruction starting as deep as given; one not given has no known stack.
    public static StackSlotProducers Producers(CilMethodBody body, params int[] depths) => new(body,
        depths.Select((depth, index) => (Offset: body.Instructions[index].Offset,
            Stack: Enumerable.Repeat(CliValueKind.NativeInt, depth).ToImmutableArray())).ToDictionary(entry => entry.Offset, entry => entry.Stack));

    public static IReadOnlyDictionary<int, int> Indices(CilMethodBody body) =>
        Enumerable.Range(0, body.Instructions.Length).ToDictionary(index => body.Instructions[index].Offset);
}
