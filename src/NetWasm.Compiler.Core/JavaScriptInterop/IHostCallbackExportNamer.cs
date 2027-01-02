// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;

namespace NetWasm.Compiler.Core.JavaScriptInterop;

/// <summary>Names the export the host calls for each delegate parameter of a <c>[JSImport]</c> method.</summary>
public interface IHostCallbackExportNamer
{
    ImmutableDictionary<(EntityKey Method, int ParameterIndex), string> Name(
        ImmutableArray<MethodDefinitionModel> importMethods, ImmutableArray<HostCallbackDeclaration> callbacks);
}
