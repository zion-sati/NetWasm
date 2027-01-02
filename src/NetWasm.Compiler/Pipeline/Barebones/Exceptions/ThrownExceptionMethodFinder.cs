// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.LibraryExceptions;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Pipeline.Barebones.Exceptions;

internal sealed class ThrownExceptionMethodFinder(ITypeFinder types, IMethodRepository methods) : IThrownExceptionMethodFinder
{
    private readonly ITypeFinder _types = types ?? throw new ArgumentNullException(nameof(types));
    private readonly IMethodRepository _methods = methods ?? throw new ArgumentNullException(nameof(methods));

    public ThrownExceptionMethods Find() => new(Find(LibraryExceptionMethods.CountMethodName), Find(LibraryExceptionMethods.ReleaseMethodName));

    private MethodInstanceModel Find(string name)
    {
        var type = _types.FindType(LibraryExceptionMethods.TypeName, "throw and catch");
        var method = type.Methods.Select(_methods.GetMethod)
            .ContractMember(candidate => candidate.Name == name, LibraryExceptionMethods.TypeName, name, "for throw and catch");
        return new(method, CliTypeIdentity.FromDefinition(type), [], method.Signature);
    }
}
