// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Interop;

namespace NetWasm.Compiler.Analysis.Reachability.ImportReading;

internal interface IJavaScriptImportReader
{
    // Adds what a JavaScript import needs; the conversions its values pass through.
    ImmutableDictionary<string, MethodInstanceModel> Read(
        MethodDefinitionModel method, JavaScriptAsyncMethodBinding? asyncBinding, ReachabilityRequirements into);
}
