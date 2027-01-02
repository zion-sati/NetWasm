// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Reflection;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.NativeMarshalling;

internal interface INativeStructCopierResolver
{
    // The copier of a struct a native signature passes; one that does not lay out natively fails the build.
    INativeStructCopier Resolve(CliTypeIdentity type, MethodImportAttributes attributes, string method);
}
