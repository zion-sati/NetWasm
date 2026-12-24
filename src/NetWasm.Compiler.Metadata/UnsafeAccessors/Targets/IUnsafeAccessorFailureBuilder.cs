// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core.UnsafeAccessors;

namespace NetWasm.Compiler.Metadata.UnsafeAccessors.Targets;

internal interface IUnsafeAccessorFailureBuilder
{
    // The binding that throws the exception the CLR throws for the failure.
    UnsafeAccessorBinding.Failure Build(UnsafeAccessorFailure failure);
}
