// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.ValueSets.Reach;

// The compiler may run an intrinsic's own code instead of its body.
internal sealed class IntrinsicValueSeeder(
    IRuntimeIntrinsicRegistry intrinsics,
    IBoundaryOpener boundaries,
    IUnseenValueConnector unseen) : IMethodValueSeeder
{
    private readonly IRuntimeIntrinsicRegistry _intrinsics = intrinsics ?? throw new ArgumentNullException(nameof(intrinsics));
    private readonly IBoundaryOpener _boundaries = boundaries ?? throw new ArgumentNullException(nameof(boundaries));
    private readonly IUnseenValueConnector _unseen = unseen ?? throw new ArgumentNullException(nameof(unseen));

    public void Seed(MethodInstanceModel method)
    {
        ArgumentNullException.ThrowIfNull(method);
        if (!_intrinsics.TryGetIntrinsic(method.Definition.Key, out _)) return;
        _boundaries.Open(method);
        _unseen.Connect(ValueNodeKey.Return(method), method.Signature.ReturnSignatureType, "an intrinsic");
    }
}
