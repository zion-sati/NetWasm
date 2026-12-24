// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Analysis.MethodLookups;

// The BindingFlags a lookup may ask with; one with any other is declined.
internal static class LookupFlags
{
    internal const int DeclaredOnly = 2;
    internal const int Instance = 4;
    internal const int Static = 8;
    internal const int Public = 16;
    internal const int NonPublic = 32;
    internal const int Default = Instance | Static | Public;
    internal const int Supported = DeclaredOnly | Instance | Static | Public | NonPublic;
}
