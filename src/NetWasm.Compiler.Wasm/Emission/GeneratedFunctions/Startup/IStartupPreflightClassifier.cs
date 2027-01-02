// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Wasm.Emission.GeneratedFunctions.Startup;

// In the order a program runs them.
internal enum StartupPreflight
{
    TypeSymbols,
    MethodSymbols,
    LocalTime,
}

internal interface IStartupPreflightClassifier
{
    // The preflight the method is, or null for any other method.
    StartupPreflight? Classify(MethodDefinitionModel method);
}
