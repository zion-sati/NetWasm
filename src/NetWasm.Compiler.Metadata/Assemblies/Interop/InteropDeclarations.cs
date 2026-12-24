// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.Assemblies.Interop;

// What a method's interop attributes declare, and what the program's host makes of it.
internal sealed record InteropDeclarations
{
    public InteropImportDeclaration? Import { get; init; }

    // An import no JavaScript host binds: calling it throws PlatformNotSupportedException.
    public InteropImportDeclaration? UnboundImport { get; init; }

    public InteropExportDeclaration? Export { get; init; }
    public WitImportDeclaration? WitImport { get; init; }
    public WitExportDeclaration? WitExport { get; init; }
    public WitPostReturnDeclaration? WitPostReturn { get; init; }

    // Whether .NET's JSImport generator wrote the method, which it marks [DebuggerNonUserCode].
    public bool IsGenerated { get; init; }

    // A generated import or export whose shape NetWasm's interop does not take, left as ordinary code.
    public DeclinedJavaScriptBinding? Declined { get; init; }

    // A generated import bound to the host is bodyless, as NetWasm's own import is.
    public bool SetsGeneratedBodyAside { get; init; }

    // An import where no JavaScript host runs the program.
    public bool RequiresHost { get; init; }

    internal static CompilerException Invalid(EntityKey method, string message) =>
        new(new CompilerDiagnostic(DiagnosticCode.UnsupportedMetadata, message, method.ToString()));
}
