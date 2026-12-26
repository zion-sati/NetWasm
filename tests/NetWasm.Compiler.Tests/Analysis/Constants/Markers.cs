// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Constants;

// The marker of an await's suspension, or none.
internal sealed class Markers(EntityKey? marker) : ISuspendPathMarkerClassifier
{
    public bool IsMarker(MethodDefinitionModel method) => method.Key == marker;
}
