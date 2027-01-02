// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

internal interface IWrittenLookupPlacer
{
    // The last compile with the members that the code of the edit looks up by name, for the edits after it.
    KeptCompilation Place(KeptCompilation kept, WrittenMethods written);
}
