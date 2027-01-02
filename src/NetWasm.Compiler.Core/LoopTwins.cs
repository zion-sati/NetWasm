// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;

namespace NetWasm.Compiler.Core;

// A method whose loops the optimizer copies without null checks, behind tests that run before anything the method does,
// has a twin the compiler provides beside it (MethodDefinitionModel.LoopTwinOf): the method's own body, compiled without
// those copies, which a failed test calls with the method's arguments. The method's function then holds one loop, so
// the engine allocates its registers as for 0.15's single loop, and the twin runs where the method would have run its
// checked loop, with the same result and exceptions. The twin has no metadata row: its token is the method's with the
// table byte 0x16, which no method token has (MethodDef is 0x06), and the method repository makes its definition when
// asked.
public static class LoopTwins
{
    private const int MethodTable = 0x06;
    private const int TwinTable = 0x16;

    // Whether a method can have a twin: a method of its assembly's MethodDef table (not one the compiler provides), not
    // a twin itself.
    public static bool Twins(MethodDefinitionModel method)
    {
        ArgumentNullException.ThrowIfNull(method);
        return Table(method.Key.MetadataToken) == MethodTable && method.LoopTwinOf is null && !method.IsRuntimeAsync;
    }

    public static bool IsTwin(EntityKey key) => Table(key.MetadataToken) == TwinTable;

    // The key of the method whose twin this key names.
    public static EntityKey Original(EntityKey twin) => IsTwin(twin)
        ? new(twin.Assembly, twin.MetadataToken & 0x00FFFFFF | MethodTable << 24)
        : throw new ArgumentException($"'{twin}' names no loop twin.", nameof(twin));

    // The twin's definition: the method's signature, declaring type and name, which stack traces show (the twin records
    // its locations in the method's frame), and nothing the method's metadata gives it besides: it is not virtual,
    // carries no interop declaration, and is never inlined, so it stays out of the function a failed test leaves.
    public static MethodDefinitionModel Definition(MethodDefinitionModel method)
    {
        if (!Twins(method)) throw new ArgumentException($"'{method.Key}' has no loop twin.", nameof(method));
        return new(Key(method.Key), method.DeclaringType, method.Name, method.IsStatic, method.Signature, RelativeVirtualAddress: 0)
        {
            LoopTwinOf = method.Key,
            GenericArity = method.GenericArity,
            IsNoInlining = true,
            IsStackTraceHidden = method.IsStackTraceHidden,
            DisablesRuntimeMarshalling = method.DisablesRuntimeMarshalling,
        };
    }

    // The twin of a method instance, over the same declaring type, method arguments and known arguments.
    public static MethodInstanceModel Of(MethodInstanceModel method)
    {
        ArgumentNullException.ThrowIfNull(method);
        return new(Definition(method.Definition), method.DeclaringType, method.MethodArguments, method.Signature)
        {
            KnownArguments = method.KnownArguments,
            ReturnedArguments = method.ReturnedArguments,
        };
    }

    // The method instance whose twin this instance is.
    public static MethodInstanceModel Original(IMethodRepository methods, MethodInstanceModel twin)
    {
        ArgumentNullException.ThrowIfNull(methods);
        ArgumentNullException.ThrowIfNull(twin);
        var original = twin.Definition.LoopTwinOf ??
            throw new ArgumentException($"'{twin.Definition.Key}' is not a loop twin.", nameof(twin));
        return new(methods.GetMethod(original), twin.DeclaringType, twin.MethodArguments, twin.Signature)
        {
            KnownArguments = twin.KnownArguments,
            ReturnedArguments = twin.ReturnedArguments,
        };
    }

    private static EntityKey Key(EntityKey method) => new(method.Assembly, method.MetadataToken & 0x00FFFFFF | TwinTable << 24);

    private static int Table(int token) => (int)((uint)token >> 24);
}
