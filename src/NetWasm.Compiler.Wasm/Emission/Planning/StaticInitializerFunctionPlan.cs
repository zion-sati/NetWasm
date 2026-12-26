// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;

namespace NetWasm.Compiler.Wasm.Emission.Planning;

// Failure is null when a failed check traps: no static constructor can end with an exception.
internal sealed record StaticInitializerFunctionPlan(
    ImmutableArray<StaticInitializerFunction> Initializers,
    StaticInitializationFailurePlan? Failure);

// The catch metadata each initializer enters its frame with, and the function that keeps and throws what it caught.
internal sealed record StaticInitializationFailurePlan(
    int CatchMetadataAddress,
    int FunctionIndex);

internal sealed record StaticInitializerFunction(
    string Key,
    int FunctionIndex,
    int InitializerIndex,
    int GuardAddress);
