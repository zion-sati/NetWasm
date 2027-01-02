// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata;

public interface ITypeFinder
{
    // The program's type of the full name, CoreLib's where others share it. A program whose assemblies declare none fails
    // naming the type and the feature that needs it, in words that complete "it is needed for".
    TypeDefinitionModel FindType(string fullName, string feature);
}
