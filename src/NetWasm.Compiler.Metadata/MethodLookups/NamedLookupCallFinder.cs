// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;

namespace NetWasm.Compiler.Metadata.MethodLookups;

internal sealed class NamedLookupCallFinder(IMemberLookupReferenceReader references, IRawMethodBodyReader bodies) : INamedLookupCallFinder
{
    private readonly IMemberLookupReferenceReader _references = references ?? throw new ArgumentNullException(nameof(references));
    private readonly IRawMethodBodyReader _bodies = bodies ?? throw new ArgumentNullException(nameof(bodies));

    public bool Finds(ManagedAssembly assembly, MemberLookup lookup)
    {
        ArgumentNullException.ThrowIfNull(assembly);
        ArgumentNullException.ThrowIfNull(lookup);
        var lookups = _references.Read(assembly.Reader, lookup.Operation);
        return !lookups.IsEmpty && assembly.Reader.MethodDefinitions.Any(method =>
        {
            var body = _bodies.Read(assembly, method);
            return body.Any(instruction => instruction.Token is { } token && lookups.Contains(token)) &&
                body.Any(instruction => instruction.StringToken is { } text && lookup.Names.Contains(Text(assembly.Reader, text)));
        });
    }

    private static string Text(MetadataReader assembly, int token) =>
        assembly.GetUserString(MetadataTokens.UserStringHandle(token & 0x00ffffff));
}
