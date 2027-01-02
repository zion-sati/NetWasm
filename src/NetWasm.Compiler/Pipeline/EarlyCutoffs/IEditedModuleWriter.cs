// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

internal interface IEditedModuleWriter
{
    // The last compile's module with an edit's functions and static data, in an array of its own, or none when it cannot be patched.
    byte[]? Write(byte[] module, EditedMethodPatch patch);
}
