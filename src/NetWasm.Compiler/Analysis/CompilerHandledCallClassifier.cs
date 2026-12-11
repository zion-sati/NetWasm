// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Analysis.Attributes;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

internal interface ICompilerHandledCallClassifier
{
    // Whether the compiler replaces a call to the method, or reads the call by its target, rather than calling its body.
    bool Handles(MethodInstanceModel method);
}

// A registered runtime intrinsic, a host import (JavaScript, WIT or native), a reachability marker and an attribute
// query: their bodies are placeholders or stubs, so what turns a call into other code (inlining, known-argument copies)
// leaves these calls as they are.
internal sealed class CompilerHandledCallClassifier(IRuntimeIntrinsicRegistry intrinsics) : ICompilerHandledCallClassifier
{
    private readonly IRuntimeIntrinsicRegistry _intrinsics = intrinsics ?? throw new ArgumentNullException(nameof(intrinsics));

    public bool Handles(MethodInstanceModel method)
    {
        ArgumentNullException.ThrowIfNull(method);
        var definition = method.Definition;
        return _intrinsics.TryGetIntrinsic(definition.Key, out _) ||
            definition.JSImport is not null || definition.WitImport is not null || definition.NativeImport is not null ||
            ReachabilityMarkers.IsMarker(method) ||
            AttributeQueryApis.IsQuery(method);
    }
}
