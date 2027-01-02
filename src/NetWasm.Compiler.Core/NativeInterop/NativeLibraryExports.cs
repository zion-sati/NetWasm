// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Core.NativeInterop;

// What wasm-ld names the parts of a linked module.
public static class NativeLibraryExports
{
    public const string StackPointer = "__stack_pointer";
    public const string FunctionTable = "__indirect_function_table";

    // Runs the constructors of the libraries' static objects; empty when they have none.
    public const string Constructors = "__wasm_call_ctors";
}
