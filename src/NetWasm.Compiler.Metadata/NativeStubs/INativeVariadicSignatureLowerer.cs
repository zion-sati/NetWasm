// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.NativeInterop;

namespace NetWasm.Compiler.Metadata.NativeStubs;

// Lowers a variadic call's signature to the native one its stub calls.
internal interface INativeVariadicSignatureLowerer
{
    MethodSignatureModel Lower(MethodSignatureModel signature, NativeVariadicCall call);
}
