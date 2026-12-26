// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Reflection.Metadata;

namespace NetWasm.Compiler.Metadata.Inputs.Definitions;

internal interface IDefinitionRenamer
{
    // The names an edited image's compiler-generated definitions have in the running program, with those of the references to
    // their members, for each that is not the image's.
    DefinitionNames Rename(MetadataReader reader, IReadOnlyDictionary<int, string> keptNames, DefinitionTokens tokens);
}
