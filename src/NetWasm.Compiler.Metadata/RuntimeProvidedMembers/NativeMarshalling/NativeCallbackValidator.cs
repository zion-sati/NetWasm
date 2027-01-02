// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.NativeMarshalling;

internal sealed class NativeCallbackValidator(INativeCallbackFinder callbacks) : INativeCallbackValidator
{
    private readonly INativeCallbackFinder _callbacks = callbacks ?? throw new ArgumentNullException(nameof(callbacks));

    public void Validate(CliTypeIdentity type, string method)
    {
        ArgumentNullException.ThrowIfNull(type);
        if (_callbacks.Find(type) is null)
        {
            throw NativeInteropRejection.For(method,
                $"Native code cannot call the delegate type '{type.FullName}': its parameters and result can be numbers, pointers, " +
                "bool, char, string, structs and delegates, a parameter also an array of such values or strings, and its calling " +
                "convention C's.");
        }
    }
}
