// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using System.Reflection.PortableExecutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.Tests.Assemblies;

// Moves every definition past any row the image has, in order, so a token read or used without translation names nothing.
internal sealed class MovedDefinitionAssigner : IDefinitionAssigner
{
    internal static int Move(int token) => token + 0x40000;

    public AssignedDefinitions Assign(AssemblyIdentity assembly, PEReader image, MetadataReader reader) => new(new(
        new[] { TableIndex.TypeDef, TableIndex.Field, TableIndex.MethodDef, TableIndex.Property, TableIndex.Event }
            .SelectMany(table => Enumerable.Range(1, reader.GetTableRowCount(table)).Select(row => (int)table << 24 | row))
            .ToDictionary(token => token, Move)), DefinitionNames.Image);
}
