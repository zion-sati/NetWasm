// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Reachability.ImportReading;

internal interface IExportConversionReader
{
    // The conversions the values of a method the program exports pass through.
    ImmutableDictionary<string, MethodInstanceModel> Read(
        MethodDefinitionModel method, JavaScriptAsyncMethodBinding? asyncBinding, ReachabilityRequirements into);
}
