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

        Assert.Equal(["A", "B", "D"], new AppendableStaticFieldReader(new Appendable()).Read(analysis, Program(), program.Services).Select(static field => field.Name));
    }

    [Fact]
    public void NeedsItsInputs()
    {
        var reader = new AppendableStaticFieldReader(new Appendable());
        var analysis = EditedMethodFixtures.Analysis(Method(0x06000001));

        Assert.Throws<ArgumentNullException>("appendable", () => new AppendableStaticFieldReader(null!));
        Assert.Throws<ArgumentNullException>("analysis", () => reader.Read(null!, Program(), EditedMethodFixtures.Metadata()));
        Assert.Throws<ArgumentNullException>("program", () => reader.Read(analysis, null!, EditedMethodFixtures.Metadata()));
        Assert.Throws<ArgumentNullException>("metadata", () => reader.Read(analysis, Program(), null!));
    }

    private sealed class Appendable : IAppendableStaticFieldClassifier
    {
        public bool IsAppendable(FieldDefinitionModel field, UnitProgramFacts program, ProgramMetadataServices metadata) => field.Name != "Not";
    }
}
