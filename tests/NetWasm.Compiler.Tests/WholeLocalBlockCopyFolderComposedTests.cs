// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.AddressTakenValues;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.AddressTakenValues.BlockCopies.BlockCopyFixtures;

namespace NetWasm.Compiler.Tests;

// The block copies the folder traces to two locals and a whole size, in bodies
// built here: addresses and lengths behind conversions, Unsafe's views, Unsafe.SizeOf
// (CoreLib's Unsafe, the one the folder knows) and a temporary, and sizes a primitive or a field-less struct declares. Values
// that two paths produce, other calls, a temporary seen more than once, an
// instantiation's constant, a struct with instance fields, a volatile copy and a
// copy between two types stay copies. A folded
// copy's destination read later in its block reads the source, but not past a
// branch target or after the source is stored.
public sealed class WholeLocalBlockCopyFolderComposedTests
{

    public static TheoryData<string, bool> Copies() => new()
    {
        { "sizeof through converted addresses", true },
        { "constant through a conversion", true },
        { "constant through an unchecked conversion", true },
        { "constant shorter than the local", false },
        { "destination from either branch", false },
        { "converted destination from either branch", false },
        { "viewed destination from either branch", false },
        { "length from either branch", false },
        { "converted length from either branch", false },
        { "addresses through AsRef", true },
        { "addresses through AsPointer", true },
        { "length a localloc's address", false },
        { "length a converted localloc address", false },
        { "address through a one-type As", false },
        { "address through another method", false },
        { "Unsafe.SizeOf", true },
        { "Unsafe.SizeOf without its type", false },
        { "length duplicated", false },
        { "length through a temporary", true },
        { "temporary stored twice", false },
        { "temporary read twice", false },
        { "temporary whose address is taken", false },
        { "temporary read before its store", false },
        { "branch target between the temporary's store and load", false },
        { "temporary stored from either branch", false },
        { "temporary converted from either branch", false },
        { "constant for an instantiation", false },
        { "constant of a field-less struct's declared size", true },
        { "constant of a struct with an instance field", false },
        { "volatile copy", false },
        { "copy between two types", false },
    };

    [Theory]
    [MemberData(nameof(Copies))]
    public void FoldsTheCopiesItTracesToTwoLocalsAndAWholeSize(string shape, bool folded)
    {
        var body = Copy(shape);

        var rewritten = Folder().Rewrite(body);

        Assert.Equal(!folded, rewritten.Instructions.Any(static instruction => instruction.Operation == CilOperation.CopyBlock));
    }

    // After the folded copy, ldloc 0 then stloc 1, the destination is read once.
    [Theory]
    [InlineData("in the copy's block", false)]
    [InlineData("after a branch target", true)]
    [InlineData("after the source is stored", true)]
    public void AReadOfTheDestinationTakesTheSourceOnlyWithinTheBlockBeforeTheSourceChanges(string read, bool kept)
    {
        var body = Body([Big, Big, Big], code =>
        {
            Addresses(code).Op(CilOperation.SizeOf, new CilOperand.TypeIdentity(Big)).Op(CilOperation.CopyBlock);
            switch (read)
            {
                case "after a branch target":
                    code.Op(CilOperation.LoadArgument, new CilOperand.Index(0)).Branch(CilOperation.BranchIfTrue, "read")
                        .Label("read");
                    break;
                case "after the source is stored":
                    code.Local(CilOperation.LoadLocal, 2).Local(CilOperation.StoreLocal, 0);
                    break;
            }
            return code.Local(CilOperation.LoadLocal, 1).Op(CilOperation.Pop).Return();
        });

        var rewritten = Folder().Rewrite(body);

        Assert.DoesNotContain(rewritten.Instructions, static instruction => instruction.Operation == CilOperation.CopyBlock);
        Assert.Equal(kept, rewritten.Instructions.Any(static instruction =>
            instruction is { Operation: CilOperation.StoreLocal, Operand: CilOperand.Index { Value: 1 } }));
        Assert.Equal(kept, rewritten.Instructions.Any(static instruction =>
            instruction is { Operation: CilOperation.LoadLocal, Operand: CilOperand.Index { Value: 1 } }));
    }
}
