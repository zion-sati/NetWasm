// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Analysis;

/// <summary>The kinds of the program items that calls, named types and runtime exceptions are (IMethodContributionItemReader numbers them all).</summary>
internal static class ProgramItemKinds
{
    public const int RuntimeTypes = 1;
    public const int ConstructedTypes = 2;
    public const int AllocatedTypes = 3;
    public const int Types = 4;
    public const int CalledMethods = 6;
    public const int NamedEntities = 7;
    public const int Fields = 8;
    public const int Dispatches = 9;
    public const int CallableMethods = 10;
    public const int CallSites = 14;
    public const int RuntimeExceptions = 15;
    public const int FieldWrites = 19;
    public const int Facts = 22;
    public const int TypeObjects = 23;
    public const int TypeFieldInitializers = 24;
    public const int FoldedTypes = 25;
}
