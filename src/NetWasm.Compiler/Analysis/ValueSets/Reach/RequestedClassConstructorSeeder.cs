// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.ValueSets.Reach;

// Some intrinsics run class constructors no instruction shows: once one of them runs, so may the constructor of each type it can be given.
internal sealed class RequestedClassConstructorSeeder(
    IRuntimeIntrinsicRegistry intrinsics,
    IReadOnlySet<RuntimeIntrinsic> requesting,
    IReadOnlyCollection<CliTypeIdentity> types,
    IClassConstructorStarter classConstructors) : IMethodValueSeeder
{
    private readonly IRuntimeIntrinsicRegistry _intrinsics = intrinsics ?? throw new ArgumentNullException(nameof(intrinsics));
    private readonly IReadOnlySet<RuntimeIntrinsic> _requesting = requesting ?? throw new ArgumentNullException(nameof(requesting));
    private readonly IReadOnlyCollection<CliTypeIdentity> _types = types ?? throw new ArgumentNullException(nameof(types));
    private readonly IClassConstructorStarter _classConstructors = classConstructors ?? throw new ArgumentNullException(nameof(classConstructors));

    public void Seed(MethodInstanceModel method)
    {
        ArgumentNullException.ThrowIfNull(method);
        if (!_intrinsics.TryGetIntrinsic(method.Definition.Key, out var intrinsic) || !_requesting.Contains(intrinsic)) return;
        foreach (var type in _types) _classConstructors.Start(type);
    }
}
