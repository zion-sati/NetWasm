// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Core.Tests;

public sealed class SuspendPathMarkerClassifierTests
{
    private const string Namespace = "System.Runtime.CompilerServices";

    private static readonly AssemblyIdentity Assembly = new("CoreLib");
    private static readonly MethodDefinitionModel Marker = Method("SuspendPath", isStatic: true);

    [Fact]
    public void RuntimeAsyncSuspendPathIsTheMarker() => Assert.True(Classifier().IsMarker(Marker));

    [Fact]
    public void AnotherMethodIsNot()
    {
        Assert.False(Classifier().IsMarker(Method("Suspend", isStatic: true)));
        Assert.False(Classifier().IsMarker(Method("SuspendPath", isStatic: false)));
        Assert.False(Classifier().IsMarker(Method("SuspendPath", isStatic: true, CliValueKind.I4)));
        Assert.False(Classifier(type: "RuntimeAsyncFrame").IsMarker(Marker));
    }

    [Fact]
    public void RejectsMissingInputs()
    {
        Assert.Throws<ArgumentNullException>(() => new SuspendPathMarkerClassifier(null!));
        Assert.Throws<ArgumentNullException>(() => Classifier().IsMarker(null!));
    }

    private static MethodDefinitionModel Method(string name, bool isStatic, params CliValueKind[] parameters) =>
        new(new(Assembly, 0x06000001), new(Assembly, 0x02000001), name, isStatic,
            MethodSignatureModel.Create(CliValueKind.Void, parameters), 1);

    private static SuspendPathMarkerClassifier Classifier(string type = "RuntimeAsync") => new(new Types(type));

    private sealed class Types(string name) : ITypeRepository
    {
        public TypeDefinitionModel GetTypeDefinition(EntityKey key) => new(key, Namespace, name, false, [], []);
    }
}
