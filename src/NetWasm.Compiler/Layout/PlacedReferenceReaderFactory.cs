// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Layout;

// The analysis reads placed references before the program's layouts are built, so the reader resolves its own.
internal static class PlacedReferenceReaderFactory
{
    internal static IPlacedReferenceReader Create(ITypeDefinitionResolver types, IFieldRepository fields, int nativeIntegerSize) =>
        new PlacedReferenceReader(types, fields, new ValueLayoutResolverFactory(new ExplicitValueLayoutResolver()),
            nativeIntegerSize == WasmTargetLayout.Wasm64.AddressSize ? WasmTargetLayout.Wasm64 : WasmTargetLayout.Wasm32);
}
