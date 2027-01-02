// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;

namespace NetWasm.Compiler.Metadata.CallReplacements;

// A call or newobj of the program, by the method that makes it and its IL offset, and the static method it calls
// instead: one that takes the same arguments and returns what the instruction leaves on the stack. A build step that
// knows a better method for a call site gives the compiler a list of these (CallReplacementListReader).
public sealed record CallReplacement(CallReplacementMethod Caller, int IlOffset, CallReplacementMethod Target);

// A method by its token in one build of an assembly: the module version tells a list made for another build.
public readonly record struct CallReplacementMethod(string Assembly, Guid ModuleVersion, int MetadataToken)
{
    public override string ToString() => $"{Assembly}:0x{MetadataToken:x8} of module version {ModuleVersion}";
}
