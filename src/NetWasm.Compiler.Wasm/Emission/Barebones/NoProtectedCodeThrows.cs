// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Wasm.Emission.Methods;

namespace NetWasm.Compiler.Wasm.Emission.Barebones;

// A module without a throw: a check that fails stops the program.
internal sealed class NoProtectedCodeThrows : IProtectedCodeThrowClassifier
{
    public bool Classify(StructuredMethod method, StructuredExceptionGroup group) => false;
}
