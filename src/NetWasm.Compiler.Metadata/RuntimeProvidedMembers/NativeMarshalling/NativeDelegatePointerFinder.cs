// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.NativeMarshalling;

internal sealed class NativeDelegatePointerFinder : INativeDelegatePointerFinder
{
    private const string WrapperName = "System.Runtime.InteropServices.NativeFunctionPointerWrapper";
    private const string FieldName = "NativeFunctionPointer";

    private readonly ITypeFinderFactory _types;
    private readonly MetadataCompilationSnapshot _snapshot;
    private readonly IFieldRepository _fields;

    public NativeDelegatePointerFinder(ITypeFinderFactory types, MetadataCompilationSnapshot snapshot, IFieldRepository fields)
    {
        _types = types ?? throw new ArgumentNullException(nameof(types));
        _snapshot = snapshot ?? throw new ArgumentNullException(nameof(snapshot));
        _fields = fields ?? throw new ArgumentNullException(nameof(fields));
    }

    public FieldInstanceModel Find()
    {
        var wrapper = _types.Create(_snapshot).FindType(WrapperName, "a delegate over a native function");
        var field = wrapper.Fields.Select(_fields.GetField)
            .ContractMember(static field => field.Name == FieldName, WrapperName, FieldName);
        return new(field, CliTypeIdentity.FromDefinition(wrapper), field.SignatureType);
    }
}
