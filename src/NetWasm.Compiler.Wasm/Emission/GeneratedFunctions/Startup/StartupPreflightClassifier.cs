// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Wasm.Emission.GeneratedFunctions.Startup;

internal sealed class StartupPreflightClassifier(ITypeRepository types) : IStartupPreflightClassifier
{
    private readonly ITypeRepository _types = types ?? throw new ArgumentNullException(nameof(types));

    public StartupPreflight? Classify(MethodDefinitionModel method)
    {
        ArgumentNullException.ThrowIfNull(method);
        (StartupPreflight Preflight, string Type)? named = method.Name switch
        {
            "LoadTypeSymbols" => (StartupPreflight.TypeSymbols, "ProgramSidecars"),
            "LoadMethodSymbols" => (StartupPreflight.MethodSymbols, "ProgramSidecars"),
            "EnsureLocalTimeReady" => (StartupPreflight.LocalTime, "PlatformServices"),
            _ => null,
        };
        if (named is not { } found || !method.IsStatic || method.Signature.ReturnType != CliValueKind.Void ||
            !method.Signature.ParameterTypes.IsEmpty)
        {
            return null;
        }
        var type = _types.GetTypeDefinition(method.DeclaringType);
        return type.Namespace == "System.Runtime.InteropServices" && type.Name == found.Type ? found.Preflight : null;
    }
}
