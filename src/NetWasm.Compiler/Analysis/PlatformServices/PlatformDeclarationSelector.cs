// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.PlatformServices;

// The application's own declaration takes precedence over a package's, so an application can replace or extend it.
internal sealed class PlatformDeclarationSelector : IPlatformDeclarationSelector
{
    public PlatformDeclaration Select(ImmutableArray<PlatformDeclaration> declarations, AssemblyIdentity application)
    {
        foreach (var declaration in declarations)
        {
            if (declaration.Assembly == application) return declaration;
        }

        if (declarations.Length > 1)
        {
            throw InvalidPlatform.Because("a program declares one platform, but " +
                string.Join(" and ", declarations.Select(declaration => $"'{declaration.Assembly.Name}'")) +
                " declare one each; declare the platform in the application to choose");
        }

        return declarations[0];
    }
}
