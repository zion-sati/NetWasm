// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Core.StructComparisons;

/// <summary>What answers for one field of a struct ValueType compares or hashes.</summary>
public enum FieldAnswer
{
    /// <summary>Its bits, its number or, for a reference, the object's own method.</summary>
    Value,

    /// <summary>The method its struct type declares.</summary>
    OwnMethod,

    /// <summary>The method the struct type in a nullable declares, or nothing for an empty one.</summary>
    NullableOwnMethod,

    /// <summary>Nothing: .NET refuses to compare an inline array that does not do it itself.</summary>
    InlineArray,
}
