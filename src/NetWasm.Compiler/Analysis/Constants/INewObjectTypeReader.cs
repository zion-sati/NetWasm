// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Constants;

internal interface INewObjectTypeReader
{
    // The exact class of the object the instruction pushes, which is never null; null where it may push null or an object
    // of a class not known.
    CliTypeIdentity? Read(CilMethodBody body, CilInstruction instruction);
}
