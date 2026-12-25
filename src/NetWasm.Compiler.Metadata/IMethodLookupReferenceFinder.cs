// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Reflection.Metadata;

namespace NetWasm.Compiler.Metadata;

public interface IMethodLookupReferenceFinder
{
    // Whether an assembly looks a type's methods up by name (Type.GetMethod), which the compiler answers by those there are.
    bool Finds(MetadataReader assembly);
}
