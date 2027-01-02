// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Metadata.Inputs;

/// <summary>
/// A definition the last compile had and this one doesn't. This one's metadata can't name it any more, so it has its name, and
/// the token and the name of the type that declared it, which for a type are its own.
/// </summary>
public sealed record RemovedDefinition(int Token, string Name, int Owner, string OwnerName)
{
    public bool IsVirtual { get; init; }

    public override string ToString() => Owner == Token ? Name : $"{OwnerName}.{Name}";
}
