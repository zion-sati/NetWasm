// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.NativeMarshalling;

namespace NetWasm.Compiler.Metadata.Tests.RuntimeProvidedMembers.NativeMarshalling;

// A handle type of the given family, or none, and its constructor.
internal sealed class Handles(HandleKind? kind) : INativeHandleKindFinder, INativeHandleConstructorResolver
{
    public List<string> Positions { get; } = [];

    public HandleKind? Find(CliTypeIdentity type) => kind;

    public MethodInstanceModel Resolve(CliTypeIdentity type, HandleKind handleKind, string position, string method)
    {
        Positions.Add(position);
        var key = new EntityKey(new("Native"), 0x06000001);
        var constructor = new MethodDefinitionModel(key, key, ".ctor", false, new(CliValueKind.Void, []), 0);
        return new(constructor, type, [], constructor.Signature);
    }
}
