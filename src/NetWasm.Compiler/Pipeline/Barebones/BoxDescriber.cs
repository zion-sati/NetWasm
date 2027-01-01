// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Analysis.GenericCycles;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Pipeline.Barebones;

// Most boxes are in no source line: Equals and GetHashCode of an enum, or of a struct that does not declare them, take the value as an
// object, and so does a collection or a record that compares such structs. The types of the library compare without one.
internal sealed class BoxDescriber(ITypeDisplayNamer names) : IBoxDescriber
{
    private readonly ITypeDisplayNamer _names = names ?? throw new ArgumentNullException(nameof(names));

    public string Describe(CliTypeIdentity type, ProgramReachability program)
    {
        ArgumentNullException.ThrowIfNull(type);
        ArgumentNullException.ThrowIfNull(program);
        var name = _names.Name(type);
        return program.TypeDefinitions.ResolveTypeIdentity(type) switch
        {
            var definition when CoreLibrary.Declares(definition.Key) => $"boxing {name}",
            { IsEnum: true } => $"boxing {name} (to compare values of an enum, use ==)",
            _ => $"boxing {name} (comparing or hashing it boxes too, unless it implements IEquatable<{name}> and GetHashCode, as a record struct does)",
        };
    }
}
