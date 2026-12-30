// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.LocalValues;
using NetWasm.Compiler.Analysis.Loops;
using NetWasm.Compiler.Analysis.Loops.CheckedSpans;
using NetWasm.Compiler.Analysis.Loops.InvariantSlots;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Tests.Analysis.Loops.ByRefVersioning;
using static NetWasm.Compiler.Tests.Analysis.Loops.ByRefVersioning.ByRefFixtures;
using static NetWasm.Compiler.Tests.Analysis.Loops.FieldLocals.FieldLocalsKit;

namespace NetWasm.Compiler.Tests.Analysis.Loops.CheckedSpans;

// A loop that adds an element to a span while there is room: `if ((uint)count >= (uint)length) goto rare; ref span[count]`.
internal static class CheckedSpanKit
{
    internal const int Span = 0;
    internal const int Room = 1;
    internal const int Place = 2;
    internal const int Counter = 3;
    internal const int SpanCopy = 4;
    internal const int RoomCopy = 5;
    internal const int PlaceCopy = 6;
    internal const int Whole = 7;
    internal const int OtherSpan = 8;

    private static readonly CliTypeIdentity NativeInt = CliTypeIdentity.Primitive("i", CliValueKind.NativeInt);

    internal static CilMethodBody Loop(Func<CilBuilder, CilBuilder>? body = null, Func<CilBuilder, CilBuilder>? ahead = null) => Method(code =>
        (body ?? Checked)((ahead ?? (static code => code))(code).Branch(CilOperation.Branch, "test").Label("start"))
            .Label("rare").Get(Counter).Int(1).Op(CilOperation.Add).Set(Counter)
            .Label("test").Get(Counter).Int(10).Branch(CilOperation.BranchIfLessThanSigned, "start").Return());

    internal static CilMethodBody Method(Func<CilBuilder, CilBuilder> write) => new(Owner, 4,
        [CliValueKind.ManagedAddress, CliValueKind.I4, CliValueKind.I4, CliValueKind.I4, CliValueKind.ManagedAddress, CliValueKind.I4, CliValueKind.I4,
            CliValueKind.NativeInt, CliValueKind.ManagedAddress],
        write(new CilBuilder()).Build())
    {
        LocalSignatureTypes = [ByRefFixtures.Reference, Integer, Integer, Integer, ByRefFixtures.Reference, Integer, Integer, NativeInt, ByRefFixtures.Reference],
    };

    internal static CilBuilder Checked(CilBuilder code) => code.Check().Element();

    internal static CilBuilder Check(this CilBuilder code, int place = Place, int room = Room) =>
        code.Get(place).Get(room).Branch(CilOperation.BranchIfGreaterThanOrEqualUnsigned, "rare");

    internal static CilBuilder Element(this CilBuilder code, int span = Span, int place = Place) =>
        code.Get(span).Get(place).Op(CilOperation.ConvertNativeUInt).Call(AddNative).Drop();

    internal static CheckedSpanAccessFinder Finder()
    {
        var values = new HeldValueRunner(new StoredLocalValueReader(new PlainSumSignReader()));
        return new(new ByRefFixtures.Intrinsics(), new LocalMethodReader(new AddressTakenVariableFinder()),
            new LocalLoadReader(new LocalValueFlow(Graphs, values, new HeldValueJoiner()), values));
    }

    internal static MethodBranchLayout LayoutOf(CilMethodBody body) => new MethodBranchLayoutReader(new NonFallthroughEntryFinder()).Read(body);

    internal static ShapedLoop[] LoopsOf(CilMethodBody body) => [.. new JumpEnteredLoopFinder().Find(body.Instructions, Indices(body), 1000)];
}
