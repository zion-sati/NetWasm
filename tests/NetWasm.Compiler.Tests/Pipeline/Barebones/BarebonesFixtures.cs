// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Pipeline;
using NetWasm.Compiler.Tests.Pipeline.ModuleEmission;

namespace NetWasm.Compiler.Tests.Pipeline.Barebones;

internal static class BarebonesFixtures
{
    // A program whose types resolve to a class of their own name, and whose delegate types are those named Handler.
    public static ProgramReachability Program(ReachableProgram? program = null) => new(
        program ?? ValidationTestData.Program(), ValidationTestData.Types(), ValidationTestData.Fields(), ValidationTestData.Methods(),
        EmissionFixtures.Fake<ITypeClassifier>((_, arguments) => ((EntityKey)arguments[0]!).MetadataToken == Handler),
        EmissionFixtures.Fake<ITypeDefinitionResolver>((_, arguments) => Definition((CliTypeIdentity)arguments[0]!)),
        EmissionFixtures.Fake<ITypeIdentityResolver>((_, _) => null),
        ValidationTestData.MethodInstances(),
        EmissionFixtures.Fake<ISymbolFormatter>((_, arguments) => ((MethodDefinitionModel)arguments[0]!).Name),
        EmissionFixtures.Fake<IRuntimeIntrinsicRegistry>((_, _) => null));

    public static CliTypeIdentity Class(string name) => CliTypeIdentity.Named(EmissionFixtures.App, "", name, false);

    public static MethodInstanceModel Method(int token, string name, CliTypeIdentity? type = null) => ValidationTestData.Instance() with
    {
        Definition = ValidationTestData.Method() with { Key = new(EmissionFixtures.App, token), Name = name },
        DeclaringType = type ?? Class("Owner"),
    };

    private const int Handler = 0x02000099;

    private static TypeDefinitionModel Definition(CliTypeIdentity type) => ValidationTestData.Type() with
    {
        Key = new(EmissionFixtures.App, type.FullName == "Handler" ? Handler : 0x02000001),
        Name = type.FullName!,
    };
}
