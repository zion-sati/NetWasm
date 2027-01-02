// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.NativeInterop;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.NativeMarshalling;

internal interface INativeCallbackArrayClassifier
{
    // The callback's arguments are Invoke's parameters after `leading` others.
    NativeArgumentStreams Classify(int parameter, int leading, MethodSignatureModel invoke, NativeImportDeclaration declaration, string method);
}
