// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.NativeMarshalling;

internal sealed class NativeLastErrorMemberFinder : INativeLastErrorMemberFinder
{
    private const string MarshalName = "System.Runtime.InteropServices.Marshal";

    private readonly ITypeFinderFactory _types;
    private readonly MetadataCompilationSnapshot _snapshot;
    private readonly IMethodRepository _methods;

    public NativeLastErrorMemberFinder(ITypeFinderFactory types, MetadataCompilationSnapshot snapshot, IMethodRepository methods)
    {
        _types = types ?? throw new ArgumentNullException(nameof(types));
        _snapshot = snapshot ?? throw new ArgumentNullException(nameof(snapshot));
        _methods = methods ?? throw new ArgumentNullException(nameof(methods));
    }

    public NativeLastErrorMembers Find()
    {
        var marshal = _types.Create(_snapshot).FindType(MarshalName, "a DllImport with SetLastError");
        return new(Method(marshal, "SetLastSystemError"), Method(marshal, "GetLastSystemError"),
            Method(marshal, "SetLastPInvokeError"));
    }

    private MethodInstanceModel Method(TypeDefinitionModel marshal, string name)
    {
        var method = marshal.Methods.Select(_methods.GetMethod)
            .ContractMember(method => method.Name == name, MarshalName, name);
        return new(method, CliTypeIdentity.FromDefinition(marshal), [], method.Signature);
    }
}
