// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.NativeMarshalling;

// StringBuilderMarshaler's methods for one encoding: a builder's native buffer, and the builder's text read back from it.
internal sealed record NativeStringBuilderMethods(MethodInstanceModel ToNative, MethodInstanceModel ToManaged);
