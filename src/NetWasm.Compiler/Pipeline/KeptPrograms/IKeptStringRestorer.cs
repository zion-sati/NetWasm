// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Pipeline.EarlyCutoffs;

namespace NetWasm.Compiler.Pipeline.KeptPrograms;

/// <summary>
/// Gives edited methods the strings they loaded when the program was kept, so that what else they add to the program can be
/// compared with what they added then.
/// </summary>
internal interface IKeptStringRestorer
{
    EditedMethods Restore(EarlyCutoffRequest request, EditedMethods edited, ReachableProgram program);
}
