// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.UnsafeAccessors;
using NetWasm.Compiler.Metadata.UnsafeAccessors;

namespace NetWasm.Compiler.Tests.Analysis;

public sealed class UnsafeAccessorFieldExposureTests
{
    private static readonly AssemblyIdentity Assembly = new("Accessors");
    private static readonly FieldInstanceModel Field = new(
        new FieldDefinitionModel(new EntityKey(Assembly, 0x04000001), new EntityKey(Assembly, 0x02000002), "_cache",
            CliValueKind.ManagedReference, IsStatic: true),
        CliTypeIdentity.Named(Assembly, "Fixture", "Holder", false),
        CliTypeIdentity.FromStackKind(CliValueKind.ManagedReference));

    [Fact]
    public void AFieldIsExposedWhenAnAccessorReturnsItsReference()
    {
        var plain = Method(1, accessor: false);
        var accessor = Method(2, accessor: true);
        var classifier = new Classifier(accessor.Key);
        var exposure = new UnsafeAccessorFieldExposure([plain, accessor], classifier);

        Assert.True(exposure.Exposes(Field));
        // Only accessor declarations are asked.
        Assert.Equal([accessor.Key], classifier.Asked);
        Assert.False(new UnsafeAccessorFieldExposure([plain, accessor], new Classifier(null)).Exposes(Field));
        Assert.False(new UnsafeAccessorFieldExposure([plain], new Classifier(plain.Key)).Exposes(Field));
    }

    [Fact]
    public void RejectsMissingDependenciesAndInputs()
    {
        Assert.Throws<ArgumentNullException>(() => new UnsafeAccessorFieldExposure([], null!));
        Assert.Throws<ArgumentNullException>(() => new UnsafeAccessorFieldExposure(null!, new Classifier(null)).Exposes(Field));
        Assert.Throws<ArgumentNullException>(() => new UnsafeAccessorFieldExposure([], new Classifier(null)).Exposes(null!));
    }

    private static MethodDefinitionModel Method(int row, bool accessor) =>
        new(new EntityKey(Assembly, 0x06000000 + row), new EntityKey(Assembly, 0x02000003), $"M{row}", true,
            new MethodSignatureModel(CliTypeIdentity.FromStackKind(CliValueKind.Void), []), accessor ? 0 : 0x2000 + row)
        {
            UnsafeAccessor = accessor ? new UnsafeAccessorDeclaration((int)UnsafeAccessorMemberKind.StaticField, "_cache", true, false) : null,
        };

    // Answers yes for one method, and records the methods it was asked about.
    private sealed class Classifier(EntityKey? exposing) : IUnsafeAccessorFieldExposureClassifier
    {
        internal List<EntityKey> Asked { get; } = [];

        public bool Classify(MethodDefinitionModel method, FieldInstanceModel field)
        {
            Asked.Add(method.Key);
            return method.Key == exposing;
        }
    }
}
