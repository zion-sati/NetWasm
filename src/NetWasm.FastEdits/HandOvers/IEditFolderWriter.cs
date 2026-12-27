// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.FastEdits.Compilation;

namespace NetWasm.FastEdits.HandOvers;

internal interface IEditFolderWriter
{
    // Puts the assembly into a new folder and gives the name of that.
    string Write(EditBuild build, EmittedAssembly assembly);
}
