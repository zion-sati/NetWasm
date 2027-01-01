// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.LibraryAllocations;
using NetWasm.Compiler.Core.Types;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis.Reachability;

// A program without a runtime allocates with methods of its own library.
internal sealed class LibraryAllocationMethodFinder(ITypeFinder types, IMethodRepository methods) : IAllocationMethodFinder
{
    private readonly ITypeFinder _types = types ?? throw new ArgumentNullException(nameof(types));
    private readonly IMethodRepository _methods = methods ?? throw new ArgumentNullException(nameof(methods));

    public MethodInstanceModel? Find(CliTypeIdentity type)
    {
        ArgumentNullException.ThrowIfNull(type);
        // A string of the program's is a literal, in its static data.
        if (type.IsValueType || type.CanonicalName == "primitive:string") return null;
        var name = type.Shape == CliTypeShape.SzArray ? LibraryAllocationMethods.ArrayMethodName : LibraryAllocationMethods.ObjectMethodName;
        var allocator = _types.FindType(LibraryAllocationMethods.TypeName, "new of a class or an array, a delegate, a closure and a box");
        var method = allocator.Methods.Select(_methods.GetMethod)
            .ContractMember(candidate => candidate.Name == name, LibraryAllocationMethods.TypeName, name, "for new of a class or an array");
        return new(method, CliTypeIdentity.FromDefinition(allocator), [], method.Signature);
    }
}
