// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.ExpressionTrees;

internal interface ITreeNodeTypeReader
{
    // The type of the expression tree node an instruction pushes, when the code that builds the node tells it.
    CliTypeIdentity? Read(TreeCode code, int instruction);
}
