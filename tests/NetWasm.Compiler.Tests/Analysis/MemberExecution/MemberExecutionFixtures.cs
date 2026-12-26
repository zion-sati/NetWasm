// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.MemberExecution;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.IntermediateRepresentation.Members;
using NetWasm.Compiler.Core.Types;
using static NetWasm.Compiler.Tests.ExecutionPlannerFixture;

namespace NetWasm.Compiler.Tests.Analysis.MemberExecution;

// One answer for any of the type checks, and the types it was asked about.
internal sealed class TypeAnswers(bool answer) :
    ISupportedStructChecker, ISupportedOwnerChecker, ISupportedReceiverChecker, IConstructibleTypeChecker,
    ISupportedParameterChecker, ISupportedResultChecker, IReferenceFreeStructChecker
{
    public List<CliTypeIdentity> Asked { get; } = [];

    public bool Check(CliTypeIdentity type)
    {
        Asked.Add(type);
        return answer;
    }
}

internal static class MemberExecutionFixtures
{
    public static readonly CliTypeIdentity Void = CliTypeIdentity.FromStackKind(CliValueKind.Void);

    public static CliTypeIdentity OpenGeneric(string name, bool valueType = true) =>
        CliTypeIdentity.GenericInstantiation(Type(name, valueType), [CliTypeIdentity.GenericParameter(false, 0)]);

    public static TypeDefinitionModel Definition(int row, string name, bool isValueType = false) =>
        new(new(Assembly, 0x02000100 + row), "Fixture", name, isValueType, [], []);

    public static FieldInstanceModel Field(bool isStatic, bool isLiteral = false, CliTypeIdentity? owner = null, CliTypeIdentity? type = null) =>
        new(new FieldDefinitionModel(new(Assembly, 0x04000001), new(Assembly, 0x02000001), "F", CliValueKind.I4, isStatic)
        {
            IsLiteral = isLiteral,
        }, owner ?? Type("Owner"), type ?? Scalar);
}
