// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

// What a stored or read value holds. Memory may be seen as another type, but a reference is never seen as a number nor a
// number as a reference, so a store of one leaves a read of the other alone.
internal enum FieldStorage
{
    Values,
    // A struct, which may hold both, or a type that says neither.
    Either,
    References,
}

internal interface IFieldStorageClassifier
{
    // What a value of the type holds; null is a type not known.
    FieldStorage Classify(CliTypeIdentity? type);
}

internal sealed class FieldStorageClassifier : IFieldStorageClassifier
{
    public FieldStorage Classify(CliTypeIdentity? type) => type switch
    {
        null or
        {
            Shape: CliTypeShape.GenericTypeParameter or CliTypeShape.GenericMethodParameter or CliTypeShape.ManagedByReference or
            CliTypeShape.Modified
        } => FieldStorage.Either,
        { StackKind: CliValueKind.ManagedReference, IsValueType: false } => FieldStorage.References,
        {
            StackKind: CliValueKind.I4 or CliValueKind.I8 or CliValueKind.F4 or CliValueKind.F8 or CliValueKind.NativeInt or
            CliValueKind.V128
        } => FieldStorage.Values,
        _ => FieldStorage.Either,
    };
}
