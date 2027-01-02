// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers;

// The members of CoreLib's table of delegates native code can call, by name.
internal sealed class NativeDelegatePointerMemberFinder : INativeDelegatePointerMemberFinder
{
    private const string TableName = "System.Runtime.InteropServices.NativeDelegatePointer";

    private readonly ITypeFinderFactory _types;
    private readonly MetadataCompilationSnapshot _snapshot;
    private readonly IMethodRepository _methods;

    public NativeDelegatePointerMemberFinder(ITypeFinderFactory types, MetadataCompilationSnapshot snapshot, IMethodRepository methods)
    {
        _types = types ?? throw new ArgumentNullException(nameof(types));
        _snapshot = snapshot ?? throw new ArgumentNullException(nameof(snapshot));
        _methods = methods ?? throw new ArgumentNullException(nameof(methods));
    }

    public MethodInstanceModel Find(string name)
    {
        var table = _types.Create(_snapshot).FindType(TableName, "a native pointer to a delegate");
        var method = table.Methods.Select(_methods.GetMethod).ContractMember(method => method.Name == name, TableName, name);
        return new(method, CliTypeIdentity.FromDefinition(table), [], method.Signature);
    }
}
