// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.NativeInterop;

namespace NetWasm.Compiler.Metadata.Assemblies.Methods;

// How a P/Invoke compiles: whether its library binds; the stub that marshals its arguments, or the forwarder delegates and
// function pointers bind; and the methods those add beside it.
internal sealed record NativeImportMethods(bool Binds, NativeMarshallingStub? Stub, EntityKey? Forwarder,
    ImmutableArray<MethodDefinitionModel> Added)
{
    internal static readonly NativeImportMethods None = new(true, null, null, []);
}
