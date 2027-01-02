// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.Assemblies.Methods;

internal interface IOptionalArgumentReader
{
    // Whether a call of the method may leave out every argument: it declares no parameter, or optional ones alone.
    bool Read(MetadataCompilationSnapshot metadata, MethodDefinitionModel method);
}
