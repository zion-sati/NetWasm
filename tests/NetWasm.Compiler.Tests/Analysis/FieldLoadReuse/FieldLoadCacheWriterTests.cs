// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.FieldLoadReuse;
using NetWasm.Compiler.Core;
using Xunit;
using static NetWasm.Compiler.Tests.Analysis.FieldLoadReuse.FieldReuseFixtures;
using Slot = (bool IsArgument, int Index);

namespace NetWasm.Compiler.Tests.Analysis.FieldLoadReuse;

public sealed class FieldLoadCacheWriterTests
{
    private readonly FieldLoadCacheWriter _writer = new();

    private static FieldLoadRead Read(Slot? owner, FieldDefinitionModel field) => new(Key(owner, field), Integer);

    private static (CilOperation, int?)[] Shape(CilMethodBody body) =>
        [.. body.Instructions.Select(instruction =>
            (instruction.Operation, instruction.Operand is CilOperand.Index { Value: var index } ? index : (int?)null))];

    [Fact]
    public void AReusedSlotFieldIsKeptInALocalAndTheSlotLoadGoesWithTheReuse()
    {
        var body = Body(new CilBuilder().Local(CilOperation.LoadLocal, 0).Op(CilOperation.LoadField, On(X))
            .Local(CilOperation.LoadLocal, 0).Op(CilOperation.LoadField, On(X))
            .Local(CilOperation.LoadLocal, 1).Op(CilOperation.LoadField, On(Y)).Return());

        var written = _writer.Write(body,
            new Dictionary<int, FieldLoadRead> { [1] = Read(First, X), [3] = Read(First, X), [5] = Read(Second, Y) },
            new Dictionary<int, FieldLoadKey>(), new HashSet<int> { 3 });

        Assert.Equal([(CilOperation.LoadLocal, 0), (CilOperation.LoadField, null), (CilOperation.StoreLocal, 2),
            (CilOperation.LoadLocal, 2), (CilOperation.LoadLocal, 2), (CilOperation.LoadLocal, 1), (CilOperation.LoadField, null),
            (CilOperation.Return, null)], Shape(written));
        Assert.Equal([CliValueKind.ManagedReference, CliValueKind.ManagedReference, CliValueKind.I4], written.Locals.ToArray());
        Assert.Equal(Integer, written.LocalSignatureTypes[2]);
        Assert.Equal(body.MaxStack, written.MaxStack);
    }

    [Fact]
    public void AReusedStaticIsLoadedFromItsLocalAndAStoreKeepsACopy()
    {
        var body = Body(new CilBuilder().Op(CilOperation.LoadInt32, 1).Op(CilOperation.StoreStaticField, On(S))
            .Op(CilOperation.LoadStaticField, On(S)).Op(CilOperation.LoadInt32, 1).Op(CilOperation.StoreStaticField, On(Y))
            .Return());

        var written = _writer.Write(body, new Dictionary<int, FieldLoadRead> { [2] = Read(null, S) },
            new Dictionary<int, FieldLoadKey> { [1] = Key(null, S), [4] = Key(null, Y) }, new HashSet<int> { 2 });

        Assert.Equal([(CilOperation.LoadInt32, null), (CilOperation.Duplicate, null), (CilOperation.StoreLocal, 2),
            (CilOperation.StoreStaticField, null), (CilOperation.LoadLocal, 2), (CilOperation.LoadInt32, null),
            (CilOperation.StoreStaticField, null), (CilOperation.Return, null)], Shape(written));
        Assert.Equal(body.MaxStack + 1, written.MaxStack);
    }
}
