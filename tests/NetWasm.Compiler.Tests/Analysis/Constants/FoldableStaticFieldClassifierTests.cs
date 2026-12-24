// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Constants;

public sealed class FoldableStaticFieldClassifierTests
{
    private static readonly AssemblyIdentity Fixture = new("Foldable");
    private static readonly CliTypeIdentity Int32 = CliTypeIdentity.Primitive("i4", CliValueKind.I4);
    private static readonly FieldDefinitionModel Field = new(new(Fixture, 0x04000001), new(Fixture, 0x02000001), "Value", CliValueKind.I4, true)
    {
        SignatureType = Int32,
    };

    [Fact]
    public void AStaticFieldOfConstantStorageWithNoDataOfItsOwnFolds()
    {
        var classifier = new FoldableStaticFieldClassifier(new Storages(new(false, Int32)));

        Assert.True(classifier.Classify(Field));
        Assert.False(classifier.Classify(Field with { IsStatic = false }));
        Assert.False(classifier.Classify(Field with { IsLiteral = true }));
        Assert.False(classifier.Classify(Field with { InitialData = [1] }));
        Assert.False(new FoldableStaticFieldClassifier(new Storages(null)).Classify(Field));
        Assert.Throws<ArgumentNullException>(() => classifier.Classify(null!));
    }

    private sealed class Storages(ConstantFieldStorage? storage) : IConstantFieldStorageReader
    {
        public ConstantFieldStorage? Read(CliTypeIdentity signature) => storage;
    }
}
