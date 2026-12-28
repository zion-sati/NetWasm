// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Globalization;
using System.Text;
using System.Xml;
using Microsoft.Build.Framework;
using Microsoft.Build.Utilities;
using NetWasm.Hosting.Build.MsBuild;

namespace NetWasm.Compiler.Tasks.MsBuild;

// Packing a library: each module it bundles goes into the package at netwasm/modules/<n>/<file>, and a targets file
// for buildTransitive/<PackageId>.targets declares it, with the package id as its owner, so direct and transitive
// consumers bundle it with nothing hand-written. A second import of the targets adds items with the same paths,
// which the consumer's merge collapses.
public sealed class NetWasmWriteJavaScriptModulePackageTargetsTask : Microsoft.Build.Utilities.Task
{
    // The library's own bundled NetWasmJavaScriptModule items.
    public ITaskItem[] Modules { get; set; } = [];

    [Required]
    public string PackageId { get; set; } = string.Empty;

    [Required]
    public string TargetsPath { get; set; } = string.Empty;

    // The module files with their PackagePath metadata, and the targets file itself, for the package.
    [Output]
    public ITaskItem[] PackageFiles { get; private set; } = [];

    public override bool Execute()
    {
        var files = new List<ITaskItem>();
        var builder = new StringBuilder();
        using (var writer = XmlWriter.Create(builder, new XmlWriterSettings
        {
            Indent = true,
            OmitXmlDeclaration = true,
            NewLineChars = "\n",
        }))
        {
            writer.WriteComment($" The JavaScript modules {PackageId} ships, generated when the package was packed. ");
            writer.WriteStartElement("Project");
            writer.WriteStartElement("ItemGroup");
            var ordinal = 0;
            foreach (var module in Modules)
            {
                ordinal++;
                var source = module.GetMetadata("FullPath");
                var packagePath = $"netwasm/modules/{ordinal.ToString("D2", CultureInfo.InvariantCulture)}/{Path.GetFileName(source)}";
                var file = LiteralItem.Of(source);
                file.SetText("PackagePath", packagePath);
                files.Add(file);
                writer.WriteStartElement("NetWasmJavaScriptModule");
                writer.WriteAttributeString("Include", $"$(MSBuildThisFileDirectory)../{Escape(packagePath)}");
                writer.WriteAttributeString("Module", Escape(module.GetMetadata("Module")));
                writer.WriteAttributeString("NetWasmJavaScriptModuleOwner", Escape(PackageId));
                writer.WriteEndElement();
            }
            writer.WriteEndElement();
            writer.WriteEndElement();
        }

        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(TargetsPath))!);
        var contents = builder.Append('\n').ToString();
        // Rewriting identical contents would make every pack look changed.
        if (!File.Exists(TargetsPath) || File.ReadAllText(TargetsPath) != contents)
        {
            File.WriteAllText(TargetsPath, contents);
        }
        var targets = LiteralItem.Of(Path.GetFullPath(TargetsPath));
        targets.SetText("PackagePath", $"buildTransitive/{PackageId}.targets");
        files.Add(targets);
        PackageFiles = [.. files];
        return true;
    }

    // MSBuild reads %, $, @, ;, ', * and ? in item specs and metadata; %XX keeps them literal.
    private static string Escape(string value)
    {
        var escaped = new StringBuilder(value.Length);
        foreach (var character in value)
        {
            if (character is '%' or '$' or '@' or ';' or '\'' or '*' or '?')
            {
                escaped.Append('%').Append(((int)character).ToString("X2", CultureInfo.InvariantCulture));
            }
            else
            {
                escaped.Append(character);
            }
        }
        return escaped.ToString();
    }
}
