// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ControlFlow.StackValidation;

// Sets of the kinds a value on the evaluation stack may have.
[Flags]
internal enum StackKinds
{
    I4 = 1 << CliValueKind.I4,
    I8 = 1 << CliValueKind.I8,
    F4 = 1 << CliValueKind.F4,
    F8 = 1 << CliValueKind.F8,
    NativeInt = 1 << CliValueKind.NativeInt,
    ManagedReference = 1 << CliValueKind.ManagedReference,
    ValueType = 1 << CliValueKind.ValueType,
    ManagedAddress = 1 << CliValueKind.ManagedAddress,
    V128 = 1 << CliValueKind.V128,

    // What offsets an address, and sizes and indexes memory.
    AddressOffset = I4 | NativeInt,
    Integer = I4 | I8 | NativeInt,
    Floating = F4 | F8,
    Numeric = Integer | Floating,
}
