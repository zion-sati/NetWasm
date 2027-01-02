// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Constants;

// Gives every object an instruction pushes the one type, or says none is known.
internal sealed class NewObjectTypes(CliTypeIdentity? type = null) : INewObjectTypeReader
{
    public CliTypeIdentity? Read(CilMethodBody body, CilInstruction instruction) => type;
}
