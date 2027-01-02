// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Wasm.Emission.Instructions.Runtime;

/// <summary>The core library methods that runtime intrinsics call.</summary>
internal interface ICoreLibraryMethods
{
    /// <summary>The static <c>Object.EqualsByFirst(object, object)</c>.</summary>
    EntityKey ObjectEqualsByFirst { get; }

    /// <summary>The static <c>Object.GetValueHashCode(object)</c>.</summary>
    EntityKey ObjectGetValueHashCode { get; }

    /// <summary>The static <c>EnumAlgorithms.Format</c> that takes the enum's type handle first.</summary>
    EntityKey EnumFormat { get; }
}
