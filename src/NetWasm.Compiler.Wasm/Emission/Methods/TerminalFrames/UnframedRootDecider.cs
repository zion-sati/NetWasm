// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Wasm.Emission.Methods.TerminalFrames;

internal sealed class UnframedRootDecider : IUnframedRootDecider
{
    public bool Decide(TerminalFrameFacts facts, IReadOnlySet<StructuredBlockId> unframed) =>
        !facts.Rooted.Points.Where(point => unframed.Contains(facts.Rooted.BlockOf[point.IlOffset]))
            .SelectMany(point => point.Roots.Concat(point.ConstructorCallRoots))
            .Any(root => root.Kind == RootSourceKind.StackStorageAnchor ||
                root.Kind is RootSourceKind.Local or RootSourceKind.ManagedAddressLocal &&
                facts.Layout.LocalOffsets.ContainsKey(root.Index));
}
