// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Numbering;

namespace NetWasm.Compiler.Wasm.Emission.Planning;

internal interface IFunctionIndexResolver
{
    // The module's shared function that begins and throws a managed exception.
    OptionalFunctionIndex ManagedThrowFunction { get; }

    int Resolve(EntityKey method);

    int Resolve(string method);

    int Resolve(MethodInstanceModel method);

    int Resolve(InteropImportKey import);

    // A function's index written as a value (a function pointer), not as a call operand.
    // Compiled units rebind call operands by symbol but cannot rebind a value, so a unit
    // depends on the index itself.
    ProgramNumber Resolve(FunctionAddress address);
}

/// <summary>A method whose function index emission writes as a value.</summary>
internal readonly record struct FunctionAddress(MethodInstanceModel Method);
