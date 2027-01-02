// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.ValueSets.Reach;

internal interface IUnseenValueConnector
{
    // A value the analysis does not see goes to a node of the type, for the given reason.
    void Connect(ValueNodeKey node, CliTypeIdentity? type, string cause);
}
