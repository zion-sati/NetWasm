// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Metadata.Inputs.Definitions;

/// <summary>
/// A definition as a compile knew it: its token, its name, and a fingerprint of everything about it but its body, its name and
/// what may be added to it.
/// </summary>
public readonly record struct KeptDefinition(int Token, string Name, InputFingerprint Shape)
{
    // Its name when the C# compiler made it up.
    public string? GeneratedName => Name.StartsWith('<') ? Name : null;

    // The token of the type that declares it, or its own for a type.
    public int Owner { get; init; }

    // Whether the compile no longer had it. It keeps its token in case it comes back.
    public bool IsGone { get; init; }

    // Its nullability annotations and its mark of extension methods, which the C# compiler may move without an edit of it.
    public InputFingerprint Annotations { get; init; }

    // A method that calls of another one can reach.
    public bool IsVirtual { get; init; }

    // A field whose type had objects before an edit added it (FieldDefinitionModel.IsBesideObject).
    public bool IsBesideObject { get; init; }
}
