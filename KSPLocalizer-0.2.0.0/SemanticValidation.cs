using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace KspLocalizer;

internal static class SemanticValidation
{
    internal static bool ValidPlaceholders(string text, int count)
    {
        var slots = ExistingLocalization.Placeholder.Matches(text).Select(m => m.Groups[1].Value).ToHashSet();
        return slots.SetEquals(Enumerable.Range(1, count).Select(i => i.ToString(System.Globalization.CultureInfo.InvariantCulture)));
    }

    internal static void CheckDiagnostics(Compilation before, Compilation after, string context)
    {
        static bool Relevant(Diagnostic d) => d.Severity is DiagnosticSeverity.Error or DiagnosticSeverity.Warning;
        var baseline = before.GetDiagnostics().Where(Relevant).GroupBy(d => (d.Id, d.Severity, d.GetMessage(), d.Location.SourceTree?.FilePath)).ToDictionary(g => g.Key, g => g.Count());
        foreach (var group in after.GetDiagnostics().Where(Relevant).GroupBy(d => (d.Id, d.Severity, d.GetMessage(), d.Location.SourceTree?.FilePath)))
            if (group.Count() > baseline.GetValueOrDefault(group.Key))
                throw new InvalidDataException($"New semantic diagnostic in {context}: {group.First()}");
    }

    internal static void CheckBindings(SemanticModel before, string updated, IReadOnlyList<TextChange> changes)
    {
        var tree = before.SyntaxTree;
        var newTree = CSharpSyntaxTree.ParseText(updated, (CSharpParseOptions)tree.Options, tree.FilePath);
        var after = before.Compilation.ReplaceSyntaxTree(tree, newTree).GetSemanticModel(newTree);
        var root = newTree.GetRoot();
        var ordered = changes.OrderBy(c => c.Span.Start).ToArray();
        int Map(int position) => position + ordered.Where(c => c.Span.End <= position).Sum(c => (c.NewText?.Length ?? 0) - c.Span.Length);
        foreach (var call in tree.GetRoot().DescendantNodes().Where(n => n is InvocationExpressionSyntax or ObjectCreationExpressionSyntax or ImplicitObjectCreationExpressionSyntax))
        {
            if (!ordered.Any(c => call.Span.Contains(c.Span)) || ordered.Any(c => c.Span.Contains(call.Span))) continue;
            if (before.GetSymbolInfo(call).Symbol is not IMethodSymbol original) continue;
            var span = TextSpan.FromBounds(Map(call.SpanStart), Map(call.Span.End));
            var replacement = root.FindNode(span, getInnermostNodeForTie: true).AncestorsAndSelf().FirstOrDefault(n => n.Span == span && n.RawKind == call.RawKind);
            if (replacement == null || after.GetSymbolInfo(replacement).Symbol is not IMethodSymbol resolved || Identity(original) != Identity(resolved))
                throw new InvalidDataException($"Localization changed call binding in {tree.FilePath}: {original.ToDisplayString()}");
        }
    }

    private static string Identity(IMethodSymbol method) => method.ContainingAssembly.Identity + ":" + method.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat) + ":" + method.OriginalDefinition.GetDocumentationCommentId();
}
