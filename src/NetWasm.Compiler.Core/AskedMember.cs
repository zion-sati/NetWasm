// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Core;

public enum MemberLookupKind
{
    Method,
    Property,
    Field,
    Type,
}

/// <summary>
/// A member that a program asks a type for by its name, or a type that an accessor names, where the compiler wrote the answer into the code. The answer may change with
/// any member of that kind and name: another type's may be inherited, and a second one makes the lookup ambiguous. Without a name it is
/// every member of the kind, which code that lists them asks for.
/// </summary>
public sealed record AskedMember(MemberLookupKind Kind, string? Name);
