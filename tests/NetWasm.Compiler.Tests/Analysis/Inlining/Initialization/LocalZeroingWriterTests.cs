// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.Inlining.Initialization;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.Inlining.InliningShapes;

namespace NetWasm.Compiler.Tests.Analysis.Inlining.Initialization;

public sealed class LocalZeroingWriterTests
{
    private readonly LocalZeroingWriter _writer = new();

    // Each local's default, written into the caller's numbering of the callee's locals.
    [Fact]
    public void ZeroingWritesEachKindsDefault()
    {
        CliTypeIdentity[] locals =
        [
            Integer,
            CliTypeIdentity.Primitive("i8", CliValueKind.I8),
            CliTypeIdentity.Primitive("f4", CliValueKind.F4),
            CliTypeIdentity.Primitive("f8", CliValueKind.F8),
            CliTypeIdentity.Primitive("nativeint", CliValueKind.NativeInt),
            CliTypeIdentity.Primitive("string", CliValueKind.ManagedReference, false),
            Point,
            CliTypeIdentity.FromStackKind(CliValueKind.V128),
            CliTypeIdentity.ManagedByReference(Integer),
        ];
        var body = Body(locals, [I(0, CilOperation.Return)]);

        var zeroing = _writer.Zero(body, Enumerable.Range(0, locals.Length), 5).ToArray();

        Assert.Equal(
            [
                (CilOperation.LoadInt32, new CilOperand.ConstantI4(0)), (CilOperation.StoreLocal, Local(5)),
                (CilOperation.LoadInt64, new CilOperand.ConstantI8(0)), (CilOperation.StoreLocal, Local(6)),
                (CilOperation.LoadFloat32, new CilOperand.ConstantF4(0)), (CilOperation.StoreLocal, Local(7)),
                (CilOperation.LoadFloat64, new CilOperand.ConstantF8(0)), (CilOperation.StoreLocal, Local(8)),
                (CilOperation.LoadInt32, new CilOperand.ConstantI4(0)), (CilOperation.ConvertNativeInt, new CilOperand.None()),
                (CilOperation.StoreLocal, Local(9)),
                (CilOperation.LoadNull, new CilOperand.None()), (CilOperation.StoreLocal, Local(10)),
                (CilOperation.LoadLocalAddress, Local(11)), (CilOperation.InitializeObject, new CilOperand.TypeIdentity(Point)),
                (CilOperation.LoadLocalAddress, Local(12)),
                (CilOperation.InitializeObject, new CilOperand.TypeIdentity(locals[7])),
            ],
            zeroing);
        Assert.Throws<ArgumentNullException>(() => _writer.Zero(null!, [], 0).ToArray());
        Assert.Throws<ArgumentNullException>(() => _writer.Zero(body, null!, 0).ToArray());
    }
}
