// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Wasm.Emission.Methods;

internal interface IReturnedLocalReader
{
    // The local a returning block's instructions return, or null.
    ReturnedLocal? Read(StructuredMethod method, ImmutableArray<CilInstruction> instructions, CliTypeIdentity returnType);
}

// The local a returning block returns, the index of the first instruction of its return, the index of the one that
// leaves its value, and its type as the method's instance closes it.
internal sealed record ReturnedLocal(int Local, int Tail, int Load, CliTypeIdentity Type);

// The local a block returns: `ldloc V`, or a view of V's bytes as the return type, `ldloca V; call Unsafe.As<A, B>;
// ldobj B`, as CoreLib's Matrix4x4 and Matrix3x2 return the Impl they build: A is V's type and B the return type, of one
// size, and neither holds a reference. Nops after it change nothing the ret sees (a pass that removes instructions leaves
// nops in their place, to keep offsets), so the return is read before them. A generic method's body names its types
// open; its instance closes them, as the emitter does, and a local whose type stays open is not read (its layout is not
// known).
internal sealed class ReturnedLocalReader(IRuntimeIntrinsicRegistry intrinsics, ICilTypeOperandResolver types,
    IValueLayoutProvider values) : IReturnedLocalReader
{
    private readonly IRuntimeIntrinsicRegistry _intrinsics = intrinsics ?? throw new ArgumentNullException(nameof(intrinsics));
    private readonly ICilTypeOperandResolver _types = types ?? throw new ArgumentNullException(nameof(types));
    private readonly IValueLayoutProvider _values = values ?? throw new ArgumentNullException(nameof(values));

    public ReturnedLocal? Read(StructuredMethod method, ImmutableArray<CilInstruction> instructions, CliTypeIdentity returnType)
    {
        ArgumentNullException.ThrowIfNull(method);
        ArgumentNullException.ThrowIfNull(returnType);
        var instance = method.Header.MethodInstance;
        var end = instructions.Length;
        while (end > 0 && instructions[end - 1].Operation == CilOperation.Nop) end--;
        var value = instructions[..end];
        if (value is [.., { Operation: CilOperation.LoadLocal } load])
        {
            var whole = CilOperandReader.GetIndex(load);
            return Closed(method.Header.LocalSignatureTypes[whole], instance) is { } type
                ? new(whole, end - 1, end - 1, type)
                : null;
        }
        if (value is not [.., { Operation: CilOperation.LoadLocalAddress } address,
            { Operation: CilOperation.Call, Operand: CilOperand.MethodInstance view }, { Operation: CilOperation.LoadObject } read] ||
            !_intrinsics.TryGetIntrinsic(view.Value.Definition.Key, out var intrinsic) || intrinsic != RuntimeIntrinsic.UnsafeAs ||
            view.Value.MethodArguments is not [var from, var to])
        {
            return null;
        }
        var local = CilOperandReader.GetIndex(address);
        if (Closed(method.Header.LocalSignatureTypes[local], instance) is not { StackKind: CliValueKind.ValueType } localType ||
            Closed(from, instance) is not { } source || Closed(to, instance) is not { } target ||
            source.CanonicalName != localType.CanonicalName || target.CanonicalName != returnType.CanonicalName ||
            _types.Resolve(read, instance).CanonicalName != returnType.CanonicalName)
        {
            return null;
        }
        var sourceLayout = _values.GetValueLayout(localType);
        var targetLayout = _values.GetValueLayout(returnType);
        return sourceLayout.Size == targetLayout.Size && Plain(sourceLayout) && Plain(targetLayout)
            ? new(local, end - 3, end - 1, localType)
            : null;
    }

    private static CliTypeIdentity? Closed(CliTypeIdentity type, MethodInstanceModel? instance)
    {
        var closed = type.Substitute(instance?.DeclaringType.TypeArguments ?? [], instance?.MethodArguments ?? []);
        return closed.ContainsGenericParameters ? null : closed;
    }

    private static bool Plain(ValueLayout layout) => layout.ReferenceOffsets.IsEmpty && layout.ByReferenceOffsets.IsEmpty;
}
