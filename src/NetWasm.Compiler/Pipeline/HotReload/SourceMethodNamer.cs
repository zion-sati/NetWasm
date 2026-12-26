// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Text.RegularExpressions;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Pipeline.HotReload;

internal sealed partial class SourceMethodNamer : ISourceMethodNamer
{
    public string Name(MethodInstanceModel method)
    {
        ArgumentNullException.ThrowIfNull(method);
        var type = Assembly().Replace(method.DeclaringType.CanonicalName, "");
        return StateMachine().Match(type) is { Success: true } machine
            ? $"{machine.Groups["type"].Value}.{machine.Groups["method"].Value}"
            : $"{type}.{method.Definition.Name}";
    }

    [GeneratedRegex(@"\[[^\]]*\]", RegexOptions.CultureInvariant)]
    private static partial Regex Assembly();

    // An iterator's class, <Name>d__n in the type that has the iterator.
    [GeneratedRegex(@"^(?<type>.*)[+/]<(?<method>[^<>]+)>d__", RegexOptions.CultureInvariant)]
    private static partial Regex StateMachine();
}
