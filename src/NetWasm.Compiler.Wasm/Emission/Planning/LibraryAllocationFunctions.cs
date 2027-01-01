// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Wasm.Emission.Planning;

// The functions of the program's own library that allocate its objects and arrays, where it has no runtime for that. Each is
// missing from a program that makes none.
internal readonly record struct LibraryAllocationFunctions(OptionalFunctionIndex Object, OptionalFunctionIndex Array)
{
    // Ends the throw of an exception that another replaces. Missing from a program without a throw or without a clean-up.
    public OptionalFunctionIndex ThrownExceptionRelease { get; init; }
}
