// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.ReceiverFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.ReceiverFlow;

// The fields no IL store gives their value: a fold that reads an unwritten field as its default must not read these.
public sealed class RuntimeWrittenFieldsTests
{
    private static readonly AssemblyIdentity Assembly = new("RuntimeWritten");

    [Theory]
    [InlineData("System.Runtime.InteropServices.JavaScript", "JSObject", "_handle")]
    [InlineData("System.Runtime.InteropServices.JavaScript", "JSSubscription", "_handle")]
    [InlineData("System.Runtime.InteropServices.JavaScript", "JSSubscription", "_callbackHandle")]
    [InlineData("System", "Exception", "_message")]
    [InlineData("System", "MulticastDelegate", "_invocationList")]
    public void FieldsTheRuntimeOrInteropGlueFillAreWritten(string @namespace, string type, string field) =>
        Assert.True(Fields(@namespace, type).IsWritten(Field(field)));

    [Theory]
    [InlineData("System.Runtime.InteropServices.JavaScript", "JSException", "_error")]
    [InlineData("System", "Exception", "_innerException")]
    [InlineData("", "Holder", "_handle")]
    public void FieldsOnlyIlStoresAreNotWritten(string @namespace, string type, string field) =>
        Assert.False(Fields(@namespace, type).IsWritten(Field(field)));

    [Fact]
    public void RejectsMissingInputs()
    {
        Assert.Throws<ArgumentNullException>(() => new RuntimeWrittenFields(null!));
        Assert.Throws<ArgumentNullException>(() => Fields("", "Holder").IsWritten(null!));
    }

    private static RuntimeWrittenFields Fields(string @namespace, string type) =>
        new(new Types(new(new(Assembly, 0x02000001), @namespace, type, false, [], [])));

    private static FieldDefinitionModel Field(string name) =>
        new(new(Assembly, 0x04000001), new(Assembly, 0x02000001), name, CliValueKind.I4, false);

    private sealed class Types(TypeDefinitionModel definition) : ITypeRepository
    {
        public TypeDefinitionModel GetTypeDefinition(EntityKey key) => definition;
    }
}
