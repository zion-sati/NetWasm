// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers;

// NativeDelegatePointer.Create<TDelegate>(target): `Of(target, callback)` with the native address of the type's own callback. It
// also takes the address of StubOf, which makes that a native callback of the program, and leaves it: native code asks it for the
// callback of a delegate's pointer. Any other type keeps the C# body, which throws.
internal sealed class NativeDelegatePointerBodyBuilder : INativeDelegatePointerBodyBuilder
{
    private readonly INativeCallbackFinder _callbacks;
    private readonly INativeDelegatePointerMemberFinder _table;

    public NativeDelegatePointerBodyBuilder(INativeCallbackFinder callbacks, INativeDelegatePointerMemberFinder table)
    {
        _callbacks = callbacks ?? throw new ArgumentNullException(nameof(callbacks));
        _table = table ?? throw new ArgumentNullException(nameof(table));
    }

    public CilMethodBody? Build(MethodInstanceModel method)
    {
        ArgumentNullException.ThrowIfNull(method);
        if (method.MethodArguments is not [var type] || _callbacks.Find(type) is not { } callback) return null;
        return RuntimeProvidedBody.Of(method, maxStack: 3,
            (CilOperation.LoadArgument, new CilOperand.Index(0)),
            (CilOperation.LoadFunction, new CilOperand.MethodInstance(new(callback, type, [], callback.Signature))),
            (CilOperation.LoadFunction, new CilOperand.MethodInstance(_table.Find("StubOf"))),
            (CilOperation.Pop, new CilOperand.None()),
            (CilOperation.Call, new CilOperand.MethodInstance(_table.Find("Of"))),
            (CilOperation.Return, new CilOperand.None()));
    }
}
