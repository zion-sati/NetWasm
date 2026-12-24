// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests;

// ldloc, stloc and ldloca reach a local, ldarg, starg and ldarga an argument, by the number the IL gives; nothing else
// reaches either, a load through an address included.
public sealed class SlotAccessReaderTests
{
    public static TheoryData<CilOperation, string?> Accesses() => new()
    {
        { CilOperation.LoadLocal, "load local 3" },
        { CilOperation.StoreLocal, "store local 3" },
        { CilOperation.LoadLocalAddress, "address local 3" },
        { CilOperation.LoadArgument, "load argument 3" },
        { CilOperation.StoreArgument, "store argument 3" },
        { CilOperation.LoadArgumentAddress, "address argument 3" },
        { CilOperation.LoadInt32, null },
        { CilOperation.LoadObject, null },
        { CilOperation.StoreObject, null },
    };

    [Theory]
    [MemberData(nameof(Accesses))]
    public void ReadsTheSlotAnInstructionReaches(CilOperation operation, string? expected)
    {
        var access = new SlotAccessReader().Read(new CilInstruction(0, 1, operation, new CilOperand.Index(3)));

        Assert.Equal(expected, access is { } reached
            ? $"{Verb(reached.Kind)} {(reached.Slot.IsArgument ? "argument" : "local")} {reached.Slot.Index}"
            : null);
    }

    private static string Verb(SlotAccessKind kind) => kind switch
    {
        SlotAccessKind.Load => "load",
        SlotAccessKind.Store => "store",
        _ => "address",
    };

    [Fact]
    public void ANullInstructionThrows() => Assert.Throws<ArgumentNullException>(() => new SlotAccessReader().Read(null!));
}
