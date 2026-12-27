// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Globalization;
using System.IO;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace NetWasm.FastEdits.Compilation;

internal sealed class ProjectLoader(ICompilerArgumentReader arguments, ISourceTextReader texts, IAnalyzerReader analyzers) : IProjectLoader
{
    private readonly ICompilerArgumentReader _arguments = arguments ?? throw new ArgumentNullException(nameof(arguments));
    private readonly ISourceTextReader _texts = texts ?? throw new ArgumentNullException(nameof(texts));
    private readonly IAnalyzerReader _analyzers = analyzers ?? throw new ArgumentNullException(nameof(analyzers));

    public LoadedProject Load(IReadOnlyList<string> arguments, string folder)
    {
        var read = _arguments.Read(arguments, folder);
        // The C# compiler reads these as UTF-8, whatever the project's code page is.
        AnalyzerConfig[] files = [.. read.AnalyzerConfigPaths.Select(path => Path.GetFullPath(path, folder)).Select(static path => AnalyzerConfig.Parse(File.ReadAllText(path), path))];
        var configuration = AnalyzerConfigSet.Create(files, out var warnings);
        // An edit would not show what each build does. The C# compiler says some of it of each file.
        var all = warnings.AsEnumerable().Concat(read.SourceFiles.Concat(read.AdditionalFiles).SelectMany(file => configuration.GetOptionsForSourcePath(file.Path).Diagnostics));
        if (all.FirstOrDefault() is { } warning) throw new BuildNeededException($"The C# compiler warns about the configuration: {warning.GetMessage(CultureInfo.InvariantCulture)}");
        var values = new AnalyzerConfigValuesProvider(configuration);
        ImmutableArray<AdditionalText> additional = [.. read.AdditionalFiles.Select(file => Path.GetFullPath(file.Path, folder)).Select(path => new AdditionalFile(path, _texts.Read(path, read)))];
        var (generators, analyzers) = _analyzers.Read(read, folder);
        var driver = CSharpGeneratorDriver.Create(generators, additional, read.ParseOptions, values, new GeneratorDriverOptions(IncrementalGeneratorOutputKind.Host,
            trackIncrementalGeneratorSteps: false, baseDirectory: read.GeneratedFilesOutputDirectory ?? read.OutputDirectory));
        return new(read, folder, Compile(read, folder, configuration), driver, driver, analyzers, new(additional, values));
    }

    private SyntaxTree[] Parse(CSharpCommandLineArguments arguments)
    {
        try
        {
            return [.. arguments.SourceFiles.AsParallel().AsOrdered().Select(file => CSharpSyntaxTree.ParseText(_texts.Read(file.Path, arguments), arguments.ParseOptions, file.Path))];
        }
        catch (AggregateException failures) when (failures.InnerExceptions.OfType<BuildNeededException>().FirstOrDefault() is { } reason)
        {
            throw new BuildNeededException(reason.Message);
        }
    }

    private CSharpCompilation Compile(CSharpCommandLineArguments arguments, string folder, AnalyzerConfigSet configuration)
    {
        var references = arguments.MetadataReferences.Select(reference => MetadataReference.CreateFromFile(Path.GetFullPath(reference.Reference, folder), reference.Properties));
        return CSharpCompilation.Create(arguments.CompilationName, Parse(arguments), references, arguments.CompilationOptions
            .WithSyntaxTreeOptionsProvider(new SeverityProvider(configuration))
            .WithAssemblyIdentityComparer(DesktopAssemblyIdentityComparer.Default)
            .WithStrongNameProvider(new DesktopStrongNameProvider(arguments.KeyFileSearchPaths))
            .WithSourceReferenceResolver(new SourceFileResolver([], folder, arguments.PathMap))
            .WithXmlReferenceResolver(new XmlFileResolver(folder)));
    }
}
