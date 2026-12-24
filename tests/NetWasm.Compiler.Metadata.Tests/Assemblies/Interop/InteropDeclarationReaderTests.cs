// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Reflection.Metadata;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.Assemblies.Interop;

namespace NetWasm.Compiler.Metadata.Tests.Assemblies.Interop;

public sealed class InteropDeclarationReaderTests
{
    private static readonly MethodSignatureModel Signature = new(CliTypeIdentity.FromStackKind(CliValueKind.I4), []);

    public static TheoryData<int> Boundaries => [0, 1, 2, 3, 4, 5];

    private static InteropDeclarations Declare(int boundary) => boundary switch
    {
        0 => new() { Import = new("go", null) },
        1 => new() { UnboundImport = new("go", null) },
        2 => new() { Export = new(null) },
        3 => new() { WitImport = new("scope", "go") },
        4 => new() { WitExport = new("scope", "go") },
        _ => new() { WitPostReturn = new("scope", "go") },
    };

    [Theory]
    [MemberData(nameof(Boundaries))]
    public void AMethodDeclaresOneBoundary(int boundary)
    {
        var one = Declare(boundary);
        var two = one with { WitImport = new("scope", "a"), WitExport = new("scope", "b") };

        Assert.Same(one, Read(one));
        AttributeImage.Rejects("a method cannot declare more than one host/component interop boundary", () => Read(two));
    }

    // The host binds the import first, then a generated export may be declined.
    [Fact]
    public void ItsStepsRunInOrder()
    {
        using var image = AttributeImage.Strings([]);
        var steps = new Steps(new());

        new InteropDeclarationReader(steps, steps, steps).Read(image.Reader, image.Reader.GetMethodDefinition(image.Reader.MethodDefinitions.First()),
            AttributeImage.Key, "Go", Signature);

        Assert.Equal(["attributes 0", "import False", "export Go"], steps.Ran);
        Assert.Throws<ArgumentNullException>("signature",
            () => new InteropDeclarationReader(steps, steps, steps).Read(image.Reader, default, AttributeImage.Key, "Go", null!));
    }

    private static InteropDeclarations Read(InteropDeclarations declared)
    {
        using var image = AttributeImage.Strings([]);
        var steps = new Steps(declared);
        return new InteropDeclarationReader(steps, steps, steps).Read(image.Reader,
            image.Reader.GetMethodDefinition(image.Reader.MethodDefinitions.First()), AttributeImage.Key, "Go", Signature);
    }

    private sealed class Steps(InteropDeclarations declared) : IInteropAttributeReader, IJavaScriptImportBinder, IGeneratedExportDecliner
    {
        public List<string> Ran { get; } = [];

        public InteropDeclarations Read(MetadataReader reader, MethodDefinition method, EntityKey key, int parameterCount) =>
            Run($"attributes {parameterCount}", declared);

        public InteropDeclarations Bind(InteropDeclarations declarations, bool hasBody, MethodSignatureModel signature) =>
            Run($"import {hasBody}", declarations);

        public InteropDeclarations Decline(MetadataReader reader, MethodDefinition method, string methodName, MethodSignatureModel signature,
            InteropDeclarations declarations) => Run($"export {methodName}", declarations);

        private InteropDeclarations Run(string step, InteropDeclarations result)
        {
            Ran.Add(step);
            return result;
        }
    }
}
