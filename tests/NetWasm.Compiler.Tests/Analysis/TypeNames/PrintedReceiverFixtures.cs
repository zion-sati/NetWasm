// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.TypeNames;

using static KnownTypeNameFixtures;

// ToString() calls and the methods they may run.
internal static class PrintedReceiverFixtures
{
    internal static readonly AssemblyIdentity Home = new("PrintedReceivers");
    internal static readonly MethodInstanceModel ObjectText = Method(1, 1, "ToString");
    internal static readonly MethodInstanceModel OwnText = Method(2, 2, "ToString");

    internal static MethodInstanceModel Method(int type, int token, string name, bool isStatic = false, params CliValueKind[] parameters)
    {
        var signature = MethodSignatureModel.Create(CliValueKind.ManagedReference, parameters);
        return new(new(new(Home, 0x06000000 + token), new(Home, 0x02000000 + type), name, isStatic, signature, 0x2050) { IsVirtual = !isStatic },
            Named("Fixture", $"Type{type}"), [], signature);
    }

    internal static DispatchCallSiteModel Site(string caller, int offset, params (CliTypeIdentity Receiver, MethodInstanceModel Target)[] targets) =>
        new(caller, offset, ObjectText, [.. targets.Select(static target => new DispatchTargetModel(target.Receiver, target.Target))])
        {
            PreciseTargets = true,
        };
}

// The first type of the fixtures' assembly is System.Object.
internal sealed class ObjectSymbols : ISymbolFormatter
{
    public string Format(EntityKey key) => key.MetadataToken == 0x02000001 ? "System.Object" : "Fixture.Other";

    public string Format(MethodDefinitionModel method) => $"{Format(method.DeclaringType)}.{method.Name}";
}
