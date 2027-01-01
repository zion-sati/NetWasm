// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Linq;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Pipeline;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;
using NetWasm.Compiler.Wasm.Units;
using static NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs.EditedMethodFixtures;

namespace NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs;

public sealed class AppendableStaticFieldReaderTests
{
    // Once each, whatever the code does with them. An instance field's storage is its object's.
    [Fact]
    public void ThoseTheCodeAccessesAreRead()
    {
        using var program = new LoadedFields("public class C { public static int A, B, D, Not; public int Own; }");
        var analysis = EditedMethodFixtures.Analysis(Method(0x06000001));
        ReachabilityEntityReference Named(CilOperation operation, string name) => new(operation, program.Field(name).Key);
        analysis = analysis with
        {
            Instructions = analysis.Instructions with
            {
                Entities = [Named(CilOperation.LoadStaticField, "A"), Named(CilOperation.StoreStaticField, "A"), Named(CilOperation.StoreStaticField, "B"),
                    Named(CilOperation.LoadStaticFieldAddress, "D"), Named(CilOperation.LoadField, "Own"), Named(CilOperation.LoadStaticField, "Not"),
                    new(CilOperation.Call, new(App, 0x06000001))],
            },
        };

        Assert.Equal(["A", "B", "D"], new AppendableStaticFieldReader(new Appendable()).Read(analysis, program.Services).Select(static field => field.Definition.Name));
    }

    // An array or a span of constants names it so. One without data is an instance field here, or named by its definition too.
    [Fact]
    public void AFieldOfConstantsIsReadWhereACopyOfItIsMade()
    {
        using var program = new LoadedFields("public class C { public static int Data, Plain; }");
        var analysis = EditedMethodFixtures.Analysis(Method(0x06000001));
        FieldInstanceModel Of(FieldDefinitionModel field) => new(field, CliTypeIdentity.Named(App, "", "C", false), field.SignatureType);
        analysis = analysis with { Instructions = analysis.Instructions with { Entities = [], Fields = [Of(program.Field("Data") with { InitialData = [1, 0, 0, 0] }), Of(program.Field("Plain"))] } };

        Assert.Equal(["Data"], new AppendableStaticFieldReader(new Appendable()).Read(analysis, program.Services).Select(static field => field.Definition.Name));
    }

    // Each instantiation has one of its own. The generic type itself has none, though code of it names the field.
    [Fact]
    public void TheFieldsOfAnInstantiationAreReadAsItsOwn()
    {
        using var program = new LoadedFields("public class Each<T> { public static T One, Not; public T Own; }");
        var analysis = EditedMethodFixtures.Analysis(Method(0x06000001));
        var (number, large) = (CliTypeIdentity.FromStackKind(CliValueKind.I4), CliTypeIdentity.FromStackKind(CliValueKind.I8));
        var each = program.Metadata.Types.Single(static type => type.Name == "Each`1");
        FieldInstanceModel Of(string name, CliTypeIdentity argument) => new(program.Field(name), CliTypeIdentity.GenericInstantiation(CliTypeIdentity.FromDefinition(each), [argument]), argument);
        analysis = analysis with
        {
            Instructions = analysis.Instructions with
            {
                Entities = [new(CilOperation.LoadStaticField, program.Field("One").Key)],
                Fields = [Of("One", number), Of("Not", number), Of("Own", number), Of("One", large), new(program.Field("One"), CliTypeIdentity.FromDefinition(each), number)],
            },
        };

        Assert.Equal([Of("One", number).CanonicalName, Of("One", large).CanonicalName],
            new AppendableStaticFieldReader(new Appendable()).Read(analysis, program.Services).Select(static field => field.CanonicalName));
    }

    [Fact]
    public void NeedsItsInputs()
    {
        var reader = new AppendableStaticFieldReader(new Appendable());
        var analysis = EditedMethodFixtures.Analysis(Method(0x06000001));

        Assert.Throws<ArgumentNullException>("appendable", () => new AppendableStaticFieldReader(null!));
        Assert.Throws<ArgumentNullException>("analysis", () => reader.Read(null!, EditedMethodFixtures.Metadata()));
        Assert.Throws<ArgumentNullException>("metadata", () => reader.Read(analysis, null!));
    }

    private sealed class Appendable : IAppendableStaticFieldClassifier
    {
        public bool IsAppendable(FieldDefinitionModel field) => field.Name != "Not";
    }
}
