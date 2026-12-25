// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Reflection.Metadata;

namespace NetWasm.Compiler.Metadata.Inputs.Definitions;

internal interface IGeneratedNameChooser
{
    // The name of a compiler-generated definition the last compile did not have, which must be none that one had: what the
    // image numbers by place is numbered by the definition's own token.
    string Choose(MetadataReader reader, EntityHandle definition, DefinitionTokens tokens);
}
