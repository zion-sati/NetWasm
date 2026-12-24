// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Reflection.Metadata;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.UnsafeAccessors;

namespace NetWasm.Compiler.Metadata.UnsafeAccessors.Targets;

internal interface IUnsafeAccessorSignatureTranslator
{
    // The signature with each translated position standing for the type it names, or the CLR's failure for the names.
    UnsafeAccessorFailure? Translate(MethodSignature<CliTypeIdentity> signature, UnsafeAccessorTypeTranslations translations,
        UnsafeAccessorTypeNameScope scope, out MethodSignature<CliTypeIdentity> translated);
}
