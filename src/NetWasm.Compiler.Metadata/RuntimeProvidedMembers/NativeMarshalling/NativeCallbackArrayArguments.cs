// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Metadata.RuntimeProvidedMembers.CilBodyElements;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.NativeMarshalling;

// An array native code passes to a callback, as desktop .NET's ILNativeArrayMarshaler passes it: a new managed array of
// the size its declaration gives, null for a null pointer, filled when it goes in and written back only with [Out]. The
// memory stays native code's, but the strings that went in are freed when the ones that come out replace them.
internal static class NativeCallbackArrayArguments
{
    private static readonly CliTypeIdentity Pointer = CliTypeIdentity.FromStackKind(CliValueKind.NativeInt);

    // The size is only read for an array there is.
    public static NativeArgumentStreams Plan(int argument, CliTypeIdentity element, ImmutableArray<CilBodyElement> length,
        NativeArrayMethods methods, bool isIn, bool isOut)
    {
        var managed = new CilBodyLocal(CliTypeIdentity.SzArray(element));
        ImmutableArray<CilBodyElement> count = [Load(managed), Op(CilOperation.LoadArrayLength), Op(CilOperation.ConvertInt32)];
        return new(
            Locals: [managed],
            Marshal: Create(argument, element, length, managed,
                isIn ? [Load(managed), Argument(argument), .. count, Call(methods.ToManaged)] : []),
            Load: [Load(managed)],
            Unmarshal: isOut
                ? Unless(managed,
                [
                    .. isIn && methods.FreeContents is { } free ? [Argument(argument), .. count, Call(free)] : ImmutableArray<CilBodyElement>.Empty,
                    Load(managed), Argument(argument), .. count, Call(methods.ToNative),
                ])
                : [],
            Cleanup: []);
    }

    // Structs that convert, whose native copies native code's array holds.
    public static NativeArgumentStreams PlanStructs(int argument, CliTypeIdentity element, ImmutableArray<CilBodyElement> length,
        INativeStructCopier copier, bool isIn, bool isOut)
    {
        var managed = new CilBodyLocal(CliTypeIdentity.SzArray(element));
        var native = new CilBodyLocal(Pointer);
        var walk = new NativeStructArrayWalk(element, [Load(managed)], native);
        return new(
            Locals: [managed, native, .. walk.Locals],
            Marshal:
            [
                Argument(argument), Store(native),
                .. Create(argument, element, length, managed, isIn ? NativeStructArrayLoop.Copy(walk, copier, NativeCopyDirection.ToManaged) : []),
            ],
            Load: [Load(managed)],
            Unmarshal: isOut
                ? [.. isIn ? NativeStructArrayLoop.FreeStrings(walk, copier) : [], .. NativeStructArrayLoop.Copy(walk, copier, NativeCopyDirection.ToNative)]
                : [],
            Cleanup: []);
    }

    private static ImmutableArray<CilBodyElement> Create(int argument, CliTypeIdentity element, ImmutableArray<CilBodyElement> length,
        CilBodyLocal managed, ImmutableArray<CilBodyElement> fill)
    {
        var done = new CilBodyLabel();
        return
        [
            Op(CilOperation.LoadNull), Store(managed),
            Argument(argument), Branch(CilOperation.BranchIfFalse, done),
            .. length, Op(CilOperation.NewArray, new CilOperand.TypeIdentity(element)), Store(managed),
            .. fill,
            Mark(done),
        ];
    }

    private static ImmutableArray<CilBodyElement> Unless(CilBodyLocal isNull, ImmutableArray<CilBodyElement> elements)
    {
        var done = new CilBodyLabel();
        return [Load(isNull), Branch(CilOperation.BranchIfFalse, done), .. elements, Mark(done)];
    }
}
