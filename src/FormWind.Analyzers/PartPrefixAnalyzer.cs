using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace FormWind.Analyzers;

/// <summary>
/// FW005: a part prefix (<c>menu:</c>, <c>label:</c>, <c>header:</c> …) in a string literal given to
/// <c>TailwindProvider.SetClasses</c> for a control that does not draw that part, so the class is silently ignored at run
/// time (<c>menu:bg-white</c> on a Label). Checked only when the control's static type is a WinForms or FormWind control
/// itself: an application's own subclass may handle parts through its own <c>IStyleApplier</c>, and other libraries'
/// controls are styled by their appliers.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class PartPrefixAnalyzer : DiagnosticAnalyzer
{
    public const string DiagnosticId = "FW005";

    private static readonly DiagnosticDescriptor Rule = new DiagnosticDescriptor(
        DiagnosticId,
        "Part prefix not used by this control",
        "'{0}' has no effect on {1}: it draws no '{2}' part{3}",
        "FormWind",
        DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        description: "A part prefix styles one part of a control that draws it (a menu, a label, a header row). Given to a control without that part the class is ignored at run time. Give the class to the control that has the part, or drop the prefix.");

    private const string WinFormsAssembly = "System.Windows.Forms";
    private const string FormWindAssembly = "FormWind";
    private const string ControlType = "System.Windows.Forms.Control";

    // Every part prefix FormWind knows (TwParser.Parts; a test checks they match).
    internal static readonly ImmutableHashSet<string> KnownParts = ImmutableHashSet.Create(StringComparer.Ordinal,
        "header", "cell", "row", "row-header", "alt", "selected", "match", "group", "footer", "item", "menu", "top", "caption",
        "placeholder", "label", "hint", "error", "icon", "dot", "remove", "arrow");

    private static readonly string[] Calendar = { "menu", "selected", "item" };
    private static readonly string[] Menu = { "menu", "item", "top" };
    private static readonly string[] Title = { "label", "hint" };
    private static readonly string[] Chart = { "label" };

    // The parts each type's applier or painting reads (WinFormsApplier, ToolStripApplier, DataGridViewApplier …). A type
    // also has the parts of its base types.
    private static readonly ImmutableDictionary<string, string[]> PartsByType = new Dictionary<string, string[]>
    {
        ["System.Windows.Forms.TextBox"] = new[] { "placeholder" },
        ["System.Windows.Forms.DateTimePicker"] = Calendar,
        ["System.Windows.Forms.ToolStrip"] = Menu,
        ["System.Windows.Forms.Form"] = new[] { "caption" },
        ["System.Windows.Forms.DataGridView"] = new[] { "header", "cell", "row", "row-header", "alt", "selected", "match", "group", "footer" },
        ["System.Windows.Forms.PropertyGrid"] = new[] { "header", "selected" },
        ["System.Windows.Forms.TabControl"] = new[] { "selected" },
        ["FormWind.TwTextBox"] = new[] { "placeholder" },
        ["FormWind.TwNumberBox"] = new[] { "arrow" },
        ["FormWind.TwDatePicker"] = Calendar,
        ["FormWind.TwPeriodPicker"] = Calendar,
        ["FormWind.TwCalendar"] = Calendar,
        ["FormWind.TwTabStrip"] = new[] { "selected", "item" },
        ["FormWind.TwToolbar"] = Menu,
        ["FormWind.TwSelect"] = new[] { "menu", "item", "top", "arrow" },
        ["FormWind.TwDataList"] = new[] { "item", "selected", "row", "header" },
        ["FormWind.TwSlider"] = new[] { "item" },
        ["FormWind.TwField"] = new[] { "label", "hint", "error" },
        ["FormWind.TwSettingRow"] = Title,
        ["FormWind.TwChip"] = new[] { "icon", "dot", "remove" },
        ["FormWind.TwHeading"] = new[] { "hint" },
        ["FormWind.TwTextBlock"] = Title,
        ["FormWind.TwPageHeader"] = Title,
        ["FormWind.TwCard"] = Title,
        ["FormWind.TwPager"] = new[] { "selected", "item" },
        ["FormWind.TwChart"] = Chart,
        ["FormWind.TwDonutChart"] = Chart,
        ["FormWind.TwHeatmap"] = Chart,
        ["FormWind.TwRingChart"] = Chart,
        ["FormWind.TwSparkline"] = Chart,
        ["FormWind.TwStat"] = Chart,
        ["FormWind.TwTimeline"] = Chart,
    }.ToImmutableDictionary(StringComparer.Ordinal);

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => ImmutableArray.Create(Rule);

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.Analyze | GeneratedCodeAnalysisFlags.ReportDiagnostics);
        context.EnableConcurrentExecution();
        context.RegisterCompilationStartAction(start =>
        {
            if (start.Compilation.GetTypeByMetadataName("FormWind.TailwindProvider") is not INamedTypeSymbol provider) return;
            start.RegisterSyntaxNodeAction(node => AnalyzeInvocation(node, provider), SyntaxKind.InvocationExpression);
        });
    }

    private static void AnalyzeInvocation(SyntaxNodeAnalysisContext node, INamedTypeSymbol provider)
    {
        var invocation = (InvocationExpressionSyntax)node.Node;
        var name = invocation.Expression switch
        {
            MemberAccessExpressionSyntax member => member.Name.Identifier.ValueText,
            IdentifierNameSyntax identifier => identifier.Identifier.ValueText,
            _ => "",
        };
        if (name != "SetClasses" || invocation.ArgumentList.Arguments.Count < 2) return;
        if (node.SemanticModel.GetSymbolInfo(invocation, node.CancellationToken).Symbol is not IMethodSymbol method
            || !SymbolEqualityComparer.Default.Equals(method.ContainingType, provider)) return;
        if (invocation.ArgumentList.Arguments[1].Expression is not LiteralExpressionSyntax literal
            || !literal.IsKind(SyntaxKind.StringLiteralExpression)) return;

        var target = node.SemanticModel.GetTypeInfo(invocation.ArgumentList.Arguments[0].Expression, node.CancellationToken).Type as INamedTypeSymbol;
        if (target is null || AllowedParts(target) is not HashSet<string> allowed) return;
        Check(node, literal, target, allowed);
    }

    private static void Check(SyntaxNodeAnalysisContext context, LiteralExpressionSyntax literal, INamedTypeSymbol target, HashSet<string> allowed)
    {
        var value = literal.Token.ValueText;
        // Without escape sequences the class is marked inside the text; otherwise the whole literal is.
        bool exact = literal.Token.Text.Length == value.Length + 2 && literal.Token.Text[0] == '"';
        var hint = allowed.Count == 0 ? "" : $"; its parts are {string.Join(", ", allowed.OrderBy(p => p, StringComparer.Ordinal).Select(p => p + ":"))}";
        foreach (Match token in Regex.Matches(value, @"\S+"))
        {
            if (UnusedPart(token.Value, allowed) is not string part) continue;
            var location = exact
                ? Location.Create(literal.SyntaxTree, new Microsoft.CodeAnalysis.Text.TextSpan(literal.Token.SpanStart + 1 + token.Index, token.Length))
                : literal.GetLocation();
            context.ReportDiagnostic(Diagnostic.Create(Rule, location, token.Value, target.Name, part, hint));
        }
    }

    /// <summary>The first part prefix of <paramref name="token"/> that the control does not draw, or <c>null</c>.</summary>
    internal static string? UnusedPart(string token, ICollection<string> allowed)
    {
        // Colons inside [arbitrary values] belong to the value.
        var bracket = token.IndexOf('[');
        var head = bracket < 0 ? token : token.Substring(0, bracket);
        var segments = head.Split(':');
        for (int i = 0; i < segments.Length - 1; i++)
        {
            if (KnownParts.Contains(segments[i]) && !allowed.Contains(segments[i])) return segments[i];
        }
        return null;
    }

    /// <summary>
    /// The parts the type draws, or <c>null</c> when FW005 does not judge it: the type is not itself a WinForms or FormWind
    /// control (an application's subclass, another library's control).
    /// </summary>
    internal static HashSet<string>? AllowedParts(INamedTypeSymbol type)
    {
        if (!IsOwnControl(type)) return null;
        var allowed = new HashSet<string>(StringComparer.Ordinal);
        for (var current = type; current != null; current = current.BaseType)
        {
            if (PartsByType.TryGetValue(current.ToDisplayString(), out var parts)) allowed.UnionWith(parts);
        }
        return allowed;
    }

    // A variable of these types may hold any control (a TwSelect in a Control), so nothing is known about its parts.
    private static readonly ImmutableHashSet<string> BaseTypes = ImmutableHashSet.Create(StringComparer.Ordinal,
        ControlType, "System.Windows.Forms.ScrollableControl", "System.Windows.Forms.ContainerControl", "System.Windows.Forms.UserControl");

    private static bool IsOwnControl(INamedTypeSymbol type)
    {
        var assembly = type.ContainingAssembly?.Name;
        if (assembly != WinFormsAssembly && assembly != FormWindAssembly) return false;
        if (type.IsAbstract || BaseTypes.Contains(type.ToDisplayString())) return false;
        for (var current = type; current != null; current = current.BaseType)
            if (current.ToDisplayString() == ControlType) return true;
        return false;
    }
}
