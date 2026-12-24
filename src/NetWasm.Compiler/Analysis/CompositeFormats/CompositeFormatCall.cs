// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Analysis.CompositeFormats;

// How many objects follow the format, and whether a provider comes before it; for the params overload, an array of
// them, whose length the call site decides. Keys: the format is a resource key the call writes, each argument's
// ToString() after it, all separated by ", " (nothing for null), as string.Join over the key and the objects does.
// Builder: StringBuilder.AppendFormat, which appends the text to the builder below the provider and returns the builder.
internal readonly record struct CompositeFormatCall(int Arguments, bool Provider, bool Params = false, bool Keys = false,
    bool Builder = false)
{
    // How many parameters a method of this shape takes, StringBuilder.AppendFormat's builder aside.
    public int Parameters => (Params ? 1 : Arguments) + (Provider ? 2 : 1);
}
