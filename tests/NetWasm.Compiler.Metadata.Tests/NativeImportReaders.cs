// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Metadata.Tests;

// The declaration reader composed of its real actors.
internal static class NativeImportReaders
{
    public static NativeImportDeclarationReader Create() =>
        new(new NativeParameterFactsReader(), new NativeImportAttributeReader());
}
