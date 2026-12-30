// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Metadata.Inputs;

namespace NetWasm.Compiler.Metadata.RemainingTypes;

public interface IRemainingTypeJoiner
{
    // The compilation with the types that are gone from it and that the inputs have an older file for: what they are is
    // answered from there. Their methods have no code any more.
    MetadataCompilationSnapshot Join(MetadataCompilationSnapshot edited, CompilationInputs inputs);
}
