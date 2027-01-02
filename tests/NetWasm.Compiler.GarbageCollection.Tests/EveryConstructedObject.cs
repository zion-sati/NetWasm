// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.GarbageCollection.Tests;

// Every newobj makes an object.
internal sealed class EveryConstructedObject : IConstructedObjectClassifier
{
    public bool Classify(CilInstruction construction) => true;
}
