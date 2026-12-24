// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.CompositeFormats;

internal interface ICompositeFormatCallResolver
{
    // The call when the instruction calls string.Format(string, object...) or string.Format(IFormatProvider, string,
    // object...) with one to three objects, directly or through a method whose body only passes its parameters on to
    // it, as each library's SR.Format does, or StringBuilder.AppendFormat of those parameters; null for any other
    // instruction. CoreLib's SR.Format writes its arguments after the key instead under
    // System.Resources.UseSystemResourceKeys, so its body is read past the branch the project's switches decide: where
    // they leave `string.Join(", ", resourceFormat, p1...)`, or for an array `resourceFormat + ", " +
    // string.Join(", ", args)`, the call is one of keys.
    CompositeFormatCall? Resolve(CilInstruction instruction);
}
