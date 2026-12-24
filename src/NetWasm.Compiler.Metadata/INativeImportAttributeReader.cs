// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Reflection.Metadata;

namespace NetWasm.Compiler.Metadata;

public interface INativeImportAttributeReader
{
    // What a native import's attributes say: that [WasmImportLinkage] marks it, and why the C ABI cannot honor the
    // conventions an [UnmanagedCallConv] names (none when it can, or when the import's own DllImport names its
    // convention, as on desktop .NET).
    NativeImportAttributeFacts Read(MetadataReader metadata, MethodDefinition method, MethodImport import);
}

public sealed record NativeImportAttributeFacts(bool HasWasmImportLinkage, string? UnsupportedCallingConvention);
