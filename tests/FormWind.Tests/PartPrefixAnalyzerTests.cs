#if !NETFRAMEWORK
using System;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using FormWind.Analyzers;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using Xunit;

namespace FormWind.Tests;

/// <summary>FW005: a part prefix given to a control that does not draw that part.</summary>
public class PartPrefixAnalyzerTests
{
    private static ImmutableArray<Diagnostic> Analyze(string body)
    {
        var platform = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator);
        var references = platform.Select(path => MetadataReference.CreateFromFile(path))
            .Concat(new[] { MetadataReference.CreateFromFile(typeof(Control).Assembly.Location), MetadataReference.CreateFromFile(typeof(TailwindProvider).Assembly.Location) })
            .GroupBy(r => Path.GetFileName(r.FilePath)).Select(g => g.First());
        var source = "using System.Windows.Forms;\nusing FormWind;\n"
            + "class MyPanel : Panel { }\n"
            + "class Sample { void Init(TailwindProvider tw, Label label, TextBox box, TwSelect select, TwDatePicker date, "
            + "DataGridView grid, MenuStrip menu, MyPanel mine, Control any) {\n" + body + "\n} }";
        var compilation = CSharpCompilation.Create("Sample", new[] { CSharpSyntaxTree.ParseText(source) }, references,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
        Assert.Empty(compilation.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error));
        return compilation.WithAnalyzers(ImmutableArray.Create<DiagnosticAnalyzer>(new PartPrefixAnalyzer()))
            .GetAnalyzerDiagnosticsAsync().GetAwaiter().GetResult();
    }

    [Fact]
    public void Reports_a_part_the_control_does_not_draw()
    {
        var diagnostics = Analyze("""
            tw.SetClasses(label, "text-sm menu:bg-white dark:hover:item:text-gray-100");
            """);

        Assert.Equal(new[] { "FW005", "FW005" }, diagnostics.Select(d => d.Id).ToArray());
        var first = diagnostics.OrderBy(d => d.Location.SourceSpan.Start).First();
        Assert.Contains("'menu:bg-white' has no effect on Label", first.GetMessage());
        Assert.Equal("menu:bg-white", first.Location.SourceTree!.ToString().Substring(first.Location.SourceSpan.Start, first.Location.SourceSpan.Length));
    }

    [Fact]
    public void Names_the_parts_the_control_has()
    {
        var diagnostic = Assert.Single(Analyze("""tw.SetClasses(select, "label:text-gray-500");"""));

        Assert.Contains("its parts are arrow:, item:, menu:, top:", diagnostic.GetMessage());
    }

    [Fact]
    public void Accepts_parts_the_control_and_its_base_types_draw()
    {
        Assert.Empty(Analyze("""
            tw.SetClasses(box, "placeholder:text-gray-400");
            tw.SetClasses(select, "menu:bg-white item:hover:bg-gray-100 arrow:bg-transparent");
            tw.SetClasses(date, "placeholder:text-gray-400 menu:bg-white selected:bg-blue-600");
            tw.SetClasses(grid, "header:bg-gray-50 alt:bg-gray-50 row-header:bg-white");
            tw.SetClasses(menu, "top:text-white menu:bg-gray-800");
            tw.SetClasses(label, "bg-[#fff] hover:bg-gray-100 text-[13px]");
            """));
    }

    [Fact]
    public void Leaves_application_subclasses_and_unknown_types_alone()
    {
        Assert.Empty(Analyze("""
            tw.SetClasses(mine, "menu:bg-white");
            tw.SetClasses(any, "menu:bg-white");
            """));
    }

    [Fact]
    public void Knows_every_part_the_parser_knows() =>
        Assert.Equal(TwParser.PartNames.OrderBy(p => p, StringComparer.Ordinal),
            PartPrefixAnalyzer.KnownParts.OrderBy(p => p, StringComparer.Ordinal));
}
#endif
