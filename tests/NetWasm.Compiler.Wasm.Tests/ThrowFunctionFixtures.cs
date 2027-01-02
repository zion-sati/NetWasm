// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Numbering;
using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Compiler.Wasm.Emission.Planning;

namespace NetWasm.Compiler.Wasm.Tests;

// The methods and types of a program, and the function index each method was given.
internal sealed class ThrowProgram(IEnumerable<MethodDefinitionModel> methods) : IMethodRepository, ITypeRepository
{
    private readonly Dictionary<EntityKey, MethodDefinitionModel> _methods = methods.ToDictionary(static method => method.Key);

    public Dictionary<EntityKey, TypeDefinitionModel> Types { get; } = [];

    public MethodDefinitionModel GetMethod(EntityKey key) => _methods[key];

    public TypeDefinitionModel GetTypeDefinition(EntityKey key) => Types[key];
}

internal sealed class ThrowFunctionIndices : Dictionary<EntityKey, int>, IFunctionIndexResolver
{
    public OptionalFunctionIndex ManagedThrowFunction => OptionalFunctionIndex.At(37);

    public int Resolve(EntityKey method) => this[method];
    public int Resolve(string method) => throw new NotSupportedException();
    public int Resolve(MethodInstanceModel method) => throw new NotSupportedException();
    public ProgramNumber Resolve(FunctionAddress address) => throw new NotSupportedException();

    public int Resolve(InteropImportKey import) => throw new NotSupportedException();
}
