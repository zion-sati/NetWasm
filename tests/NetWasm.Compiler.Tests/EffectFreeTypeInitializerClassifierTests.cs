// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Diagnostics.CodeAnalysis;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Tests;

// A type initializer is effect-free when it only stores default values into its own type's static fields: a store into
// another type's field, or a field that is not static (as IL may name in stsfld), is an effect the initializer keeps.
public sealed class EffectFreeTypeInitializerClassifierTests
{
    private static readonly AssemblyIdentity Assembly = new("effect-free-initializers");
    private static readonly EntityKey Owner = new(Assembly, 0x02000001);
    private static readonly EntityKey FieldKey = new(Assembly, 0x04000001);

    [Theory]
    [InlineData(true, true, true)]
    [InlineData(false, true, false)]
    [InlineData(true, false, false)]
    public void OnlyDefaultStoresIntoItsOwnStaticsAreEffectFree(bool isStatic, bool ownType, bool effectFree)
    {
        var initializer = new MethodDefinitionModel(new(Assembly, 0x06000001), Owner, ".cctor", true,
            MethodSignatureModel.Create(CliValueKind.Void), 1);
        var field = new FieldDefinitionModel(FieldKey, ownType ? Owner : new(Assembly, 0x02000002), "value", CliValueKind.I4,
            isStatic);
        var body = new CilMethodBody(initializer, 1, [],
        [
            new(0, 1, CilOperation.LoadInt32, new CilOperand.ConstantI4(0)),
            new(1, 6, CilOperation.StoreStaticField, new CilOperand.Entity(FieldKey)),
            new(6, 7, CilOperation.Return, new CilOperand.None()),
        ]);

        Assert.Equal(effectFree, new EffectFreeTypeInitializerClassifier(new Bodies(body), new Fields(field)).Classify(initializer));
    }

    private sealed class Bodies(CilMethodBody body) : ICalleeMethodBodyReader
    {
        public bool TryReadMethodBody(MethodDefinitionModel method, [NotNullWhen(true)] out CilMethodBody? read)
        {
            read = body;
            return true;
        }

        public bool TryReadMethodBody(MethodInstanceModel method, [NotNullWhen(true)] out CilMethodBody? read) =>
            throw new InvalidOperationException("An initializer is read by its definition.");
    }

    private sealed class Fields(FieldDefinitionModel field) : IFieldRepository
    {
        public FieldDefinitionModel GetField(EntityKey key) => field;
    }
}
