// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.NativeInterop;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.NativeMarshalling;

internal interface INativeCallbackClassifier
{
    // The streams of a delegate type's native callback: each argument native code passes becomes what Invoke takes, and
    // Invoke's result what native code takes.
    NativeStubStreams Classify(MethodInstanceModel callback, MethodSignatureModel invoke, NativeFunctionPointerCall native);
}
