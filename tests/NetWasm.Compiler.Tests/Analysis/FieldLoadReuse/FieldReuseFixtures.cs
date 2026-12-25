// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.FieldLoadReuse;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using Slot = (bool IsArgument, int Index);

namespace NetWasm.Compiler.Tests.Analysis.FieldLoadReuse;

internal static class FieldReuseFixtures
{
    public static readonly AssemblyIdentity Assembly = new("fieldReuse");
    public static readonly EntityKey Holder = new(Assembly, 0x02000001);
    public static readonly FieldDefinitionModel X = new(new(Assembly, 0x04000001), Holder, "X", CliValueKind.I4, false);
    public static readonly FieldDefinitionModel Y = new(new(Assembly, 0x04000002), Holder, "Y", CliValueKind.I4, false);
    public static readonly FieldDefinitionModel S = new(new(Assembly, 0x04000003), Holder, "S", CliValueKind.I4, true);
    public static readonly Slot First = (false, 0);
    public static readonly Slot Second = (false, 1);

    public static IFieldRepository Fields { get; } = new Repository();

    public static CilOperand On(FieldDefinitionModel field) => new CilOperand.Entity(field.Key);

    public static FieldLoadKey Key(Slot? owner, FieldDefinitionModel field,
        FieldContainer container = FieldContainer.Object, FieldStorage storage = FieldStorage.Values) =>
        new(owner, field.Key.ToString(), field.Key, field.DeclaringType.ToString(), field.DeclaringType, container, storage);

    public static IFieldLoadKeyReader Keys(IFieldContainers containers) => new FieldLoadKeyReader(containers, new FieldStorageClassifier());

    public static CilMethodBody Body(CilBuilder code) => new(
        new MethodDefinitionModel(new(Assembly, 0x06000001), Holder, "Run", true,
            MethodSignatureModel.Create(CliValueKind.Void), 1),
        4, [CliValueKind.ManagedReference, CliValueKind.ManagedReference], code.Build())
    {
        LocalSignatureTypes = [AnyReference, AnyReference],
    };

    public static ControlFlowGraph Graph(CilMethodBody body) => new ControlFlowGraphBuilderFactory().Create().Build(body);

    public static readonly CliTypeIdentity AnyReference = CliTypeIdentity.Primitive("object", CliValueKind.ManagedReference, false);
    public static readonly CliTypeIdentity Integer = CliTypeIdentity.Primitive("i4", CliValueKind.I4);

    private sealed class Repository : IFieldRepository
    {
        public FieldDefinitionModel GetField(EntityKey key) =>
            key == X.Key ? X : key == Y.Key ? Y : key == S.Key ? S : throw new KeyNotFoundException();
    }
}
