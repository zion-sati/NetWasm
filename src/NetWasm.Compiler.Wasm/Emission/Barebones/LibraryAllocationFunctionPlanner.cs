// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core.LibraryAllocations;
using NetWasm.Compiler.Core.LibraryExceptions;
using NetWasm.Compiler.Wasm.Emission.Planning;

namespace NetWasm.Compiler.Wasm.Emission.Barebones;

internal sealed class LibraryAllocationFunctionPlanner(ITypeRepository types) : ILibraryAllocationFunctionPlanner
{
    private readonly ITypeRepository _types = types ?? throw new ArgumentNullException(nameof(types));

    public LibraryAllocationFunctions Plan(IReadOnlyDictionary<EntityKey, StructuredMethod> methods, FunctionIndexMap functions)
    {
        ArgumentNullException.ThrowIfNull(methods);
        ArgumentNullException.ThrowIfNull(functions);
        var allocators = MethodsOf(LibraryAllocationMethods.TypeName);
        return new(
            Find(allocators, LibraryAllocationMethods.ObjectMethodName, functions),
            Find(allocators, LibraryAllocationMethods.ArrayMethodName, functions))
        {
            ThrownExceptionRelease = Find(MethodsOf(LibraryExceptionMethods.TypeName), LibraryExceptionMethods.ReleaseMethodName, functions),
        };

        Dictionary<string, EntityKey> MethodsOf(string type) => methods.Values.Select(static method => method.Header.Method)
            .Where(method => method.DeclaringType.Assembly.Name == CoreLibrary.Name &&
                _types.GetTypeDefinition(method.DeclaringType).FullName == type)
            .ToDictionary(static method => method.Name, static method => method.Key, StringComparer.Ordinal);
    }

    private static OptionalFunctionIndex Find(Dictionary<string, EntityKey> allocators, string name, FunctionIndexMap functions) =>
        allocators.TryGetValue(name, out var method) && functions.TryGetMethod(method, out var index)
            ? new(index)
            : OptionalFunctionIndex.Missing;
}
