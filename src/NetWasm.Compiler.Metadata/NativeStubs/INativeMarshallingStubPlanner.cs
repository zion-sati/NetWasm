// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.NativeInterop;
using NetWasm.Compiler.Metadata.NativeStructs;

namespace NetWasm.Compiler.Metadata.NativeStubs;

// Plans the native signature a P/Invoke's or an unmanaged calli's marshalling stub calls, or null when it needs no stub.
internal interface INativeMarshallingStubPlanner
{
    MethodSignatureModel? Plan(MethodSignatureModel signature, NativeImportDeclaration? import, INativeStructLayoutPlanner? structs);
}
