// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Reflection.Metadata;

namespace NetWasm.Compiler.Metadata;

internal sealed class RawMethodBodyReader(IRawCilInstructionReader instructions) : IRawMethodBodyReader
{
    private readonly IRawCilInstructionReader _instructions = instructions ?? throw new ArgumentNullException(nameof(instructions));

    public ImmutableArray<RawCilInstruction> Read(ManagedAssembly assembly, MethodDefinitionHandle method)
    {
        ArgumentNullException.ThrowIfNull(assembly);
        var address = assembly.Reader.GetMethodDefinition(method).RelativeVirtualAddress;
        if (address == 0) return [];
        try
        {
            return _instructions.Read(assembly.PortableExecutableReader.GetMethodBody(address).GetILBytes()!);
        }
        catch (Exception exception) when (exception is BadImageFormatException or ArgumentException)
        {
            // A body that is no CIL, as native code and an obfuscator's decoys are, names nothing here. It fails the
            // compile only where the program reaches it.
            return [];
        }
    }
}
