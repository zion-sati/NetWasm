// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers;

namespace NetWasm.Compiler.Metadata.Tests.RuntimeProvidedMembers;

// Delegate types a test names, each with its Invoke. Those it calls native have a callback too.
internal sealed class NamedDelegateTypes : INativeDelegateTypeFinder, INativeCallbackFinder, INativeDelegateHolderFinder
{
    private static readonly AssemblyIdentity Assembly = new("Delegates");

    private readonly Dictionary<CliTypeIdentity, (MethodDefinitionModel Invoke, bool Callback)> _types = [];

    public CliTypeIdentity Add(string name, bool callback = true)
    {
        var type = CliTypeIdentity.Named(Assembly, "", name, isValueType: false);
        _types.Add(type, (new(new(Assembly, 0x06000001 + _types.Count), new(Assembly, 0x02000001 + _types.Count), "Invoke", false,
            new MethodSignatureModel(CliValueKind.Void, []), 0), callback));
        return type;
    }

    MethodDefinitionModel? INativeDelegateTypeFinder.Find(CliTypeIdentity type) => _types.TryGetValue(type, out var found) ? found.Invoke : null;

    public bool Finds(CliTypeIdentity type) => _types.ContainsKey(type);

    MethodDefinitionModel? INativeCallbackFinder.Find(CliTypeIdentity type) =>
        _types.TryGetValue(type, out var found) && found.Callback ? found.Invoke : null;
}
