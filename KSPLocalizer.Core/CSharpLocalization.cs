using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace KspLocalizer;

// Syntax-only, deliberately conservative: unknown APIs are not automatically rewritten.
internal static class CSharpLocalization
{
    private static readonly Dictionary<string, int[]> Methods = new(StringComparer.Ordinal)
    {
        ["GUILayout.Label"] = [0], ["GUILayout.Button"] = [0], ["GUILayout.Toggle"] = [1],
        ["GUILayout.Box"] = [0], ["GUILayout.RepeatButton"] = [0],
        ["GUI.Label"] = [1], ["GUI.Button"] = [1], ["GUI.Toggle"] = [2],
        ["GUI.Box"] = [1], ["GUI.RepeatButton"] = [1],
        ["GUILayout.Window"] = [3], ["GUI.Window"] = [3],
        ["ScreenMessages.PostScreenMessage"] = [0],
    };
    private static readonly Dictionary<string, string[]> Attributes = new(StringComparer.Ordinal)
    {
        ["KSPField"] = ["guiName", "guiUnits", "groupDisplayName"],
        ["KSPEvent"] = ["guiName", "groupDisplayName"],
        ["KSPAction"] = ["0"],
        ["UI_Toggle"] = ["enabledText", "disabledText"]
    };
    internal static string[] Defines = [];
    internal static SyntaxTree Parse(string source, string path) => CSharpSyntaxTree.ParseText(source,
        new CSharpParseOptions(preprocessorSymbols: Defines), path: path);
    private static string Quote(string value) => Microsoft.CodeAnalysis.CSharp.SymbolDisplay.FormatLiteral(value, true);
    private static string ShortName(string name) => name.Split('.').Last().Replace("global::", "");
    private static bool HasText(string text) => text.Any(char.IsLetter) && !text.TrimStart().StartsWith('#') &&
        !text.Contains("//") && !text.Contains('{') && !text.Contains('}') && !text.Contains('\r') && !text.Contains('\0') && !text.Contains('\t') &&
        !text.Contains("\\n", StringComparison.Ordinal) && text == text.Trim() && !text.Contains("<<0>>");

    internal static string Rewrite(string path, string source, LocalizationDatabase db, SemanticModel? model = null)
    {
        var tree = model?.SyntaxTree ?? Parse(source, path);
        if (tree.GetDiagnostics().Any(d => d.Severity == DiagnosticSeverity.Error))
        { EngineIO.Out.WriteLine($"WARNING: Skipping C# file with syntax errors: {path}"); return source; }
        var root = tree.GetRoot();
        var text = tree.GetText();
        var directives = root.DescendantTrivia(descendIntoTrivia: true)
            .Where(t => t.IsKind(SyntaxKind.RegionDirectiveTrivia) || t.IsKind(SyntaxKind.EndRegionDirectiveTrivia)).ToArray();
        var changes = new List<TextChange>();
        var commentsByLine = root.DescendantTrivia().Where(t => t.IsKind(SyntaxKind.SingleLineCommentTrivia)).ToLookup(t => text.Lines.GetLineFromPosition(t.SpanStart).LineNumber, t => t.ToString()[2..].Trim());
        foreach (var node in root.DescendantNodes().OfType<ExpressionSyntax>())
        {
            if (node is not InterpolatedStringExpressionSyntax && node is not InvocationExpressionSyntax && node is not BinaryExpressionSyntax &&
                !(node is LiteralExpressionSyntax literalNode && literalNode.IsKind(SyntaxKind.StringLiteralExpression)) &&
                !(model != null && (node is IdentifierNameSyntax or MemberAccessExpressionSyntax))) continue;
            if (changes.Any(c => c.Span.Contains(node.Span))) continue;
            if (node.DescendantTrivia().Any(t => t.IsDirective || t.IsKind(SyntaxKind.SingleLineCommentTrivia) || t.IsKind(SyntaxKind.MultiLineCommentTrivia))) continue;
            var regions = new Stack<string>();
            foreach (var d in directives)
            {
                if (d.SpanStart >= node.SpanStart) break;
                if (d.IsKind(SyntaxKind.RegionDirectiveTrivia)) regions.Push(d.ToString());
                else if (regions.Count > 0) regions.Pop();
            }
            if (regions.Any(r => r.Contains("NO_LOCALIZATION", StringComparison.OrdinalIgnoreCase))) continue;
            int line = text.Lines.GetLineFromPosition(node.SpanStart).LineNumber;
            string lineText = text.Lines[line].ToString();
            if (PatternSearch.ContainsAny(lineText, KSPLocalizer.excludeStrings)) { ModificationPreview.Note(path,line+1,"excluded by string rule"); continue; }
            var comments = commentsByLine[line].SelectMany(c => c.Split(" | ", StringSplitOptions.TrimEntries)).ToArray();
            if (comments.Contains("NO_LOCALIZATION") || comments.Contains("LOC_IGNORE")) { ModificationPreview.Note(path,line+1,"excluded by directive"); continue; }
            bool force = comments.Contains("LOCALIZE") || comments.Any(c => c.StartsWith("LOC_KEY ", StringComparison.Ordinal));
            bool attribute = IsAttribute(node, false);
            if (!attribute && !IsDisplayArgument(node, force, model)) continue;
            // Attribute arguments must remain compile-time constants; runtime calls cannot be used there.
            if (node.Ancestors().Any(a => a is AttributeSyntax) && !attribute) continue;
            if (node.Ancestors().OfType<InvocationExpressionSyntax>().Any(i => i.Expression.ToString().EndsWith("Localizer.Format", StringComparison.Ordinal))) continue;
            string value;
            var args = new List<string>();
            if (node is LiteralExpressionSyntax literal) value = literal.Token.ValueText;
            else
            {
                if (attribute) continue;
                if (node is InterpolatedStringExpressionSyntax interpolation)
                { if (!TryInterpolation(interpolation, out value, args)) continue; }
                else if (node is InvocationExpressionSyntax invocation)
                { if (!TryComposite(invocation, model, out value, args)) continue; }
                else if (node is BinaryExpressionSyntax binary && TryConcatenation(binary, model, out value, args)) { }
                else if (model != null && model.GetConstantValue(node) is { HasValue: true, Value: string constant }) value = constant;
                else continue;
            }
            if (!HasText(value) || args.Any(a => SyntaxFactory.ParseExpression(a).ContainsDiagnostics)) continue;
            if (args.Count > 0 && !SemanticValidation.ValidPlaceholders(value, args.Count)) continue;
            db.SetSource(path, line + 1, LocalizationOrigin.CSharp);
            var explicitKeys = comments.Where(c => c.StartsWith("LOC_KEY ", StringComparison.Ordinal)).ToArray();
            if (explicitKeys.Length > 1) throw new InvalidDataException($"Multiple LOC_KEY directives at {path}:{line+1}");
            var metadata = LocalizationMetadata.Parse(comments);
            if ((metadata.HasValues || explicitKeys.Length != 0) && changes.Any(c => text.Lines.GetLineFromPosition(c.Span.Start).LineNumber == line))
                throw new InvalidDataException($"Ambiguous localization metadata at {path}:{line+1}; use one display expression per line");
            string rawKey = explicitKeys.Length == 1 ? db.GetExplicitKey(explicitKeys[0][8..].Trim(), value) : db.GetOrCreateKey(value, metadata.Context);
            db.ApplyMetadata(rawKey, metadata.Context, metadata.Comment, metadata.Group);
            string key = Quote("#" + rawKey);
            string replacement = attribute ? key : "global::KSP.Localization.Localizer.Format(" + key +
                (args.Count == 0 ? "" : ", " + string.Join(", ", args)) + ")";
            changes.Add(new TextChange(node.Span, replacement));
            ModificationPreview.Note(path,line+1,"localized",rawKey);
        }
        if (changes.Count == 0) return source;
        string result = text.WithChanges(changes).ToString();
        if (CSharpSyntaxTree.ParseText(result, (CSharpParseOptions)tree.Options, path).GetDiagnostics().Any(d => d.Severity == DiagnosticSeverity.Error))
            throw new InvalidDataException($"Generated invalid C# in {path}");
        if (model != null && KspCSLocalizer.ValidateSemantic)
            SemanticValidation.CheckBindings(model, result, changes);
        return result;
    }

    private static bool IsAttribute(ExpressionSyntax node, bool force)
    {
        if (node.Parent is not AttributeArgumentSyntax arg || arg.Parent?.Parent is not AttributeSyntax attr) return false;
        string name = ShortName(attr.Name.ToString());
        if (name.EndsWith("Attribute", StringComparison.Ordinal)) name = name[..^9];
        string field = arg.NameEquals?.Name.Identifier.ValueText ?? arg.NameColon?.Name.Identifier.ValueText ??
            attr.ArgumentList!.Arguments.IndexOf(arg).ToString();
        return LocalizationRules.Decide("attribute", name + "." + field, Attributes.TryGetValue(name, out var fields) && fields.Contains(field), force);
    }
    private static bool IsDisplayArgument(ExpressionSyntax node, bool force, SemanticModel? model)
    {
        while (node.Parent is ParenthesizedExpressionSyntax || node.Parent is ConditionalExpressionSyntax conditional && (conditional.WhenTrue == node || conditional.WhenFalse == node))
            node = (ExpressionSyntax)node.Parent;
        if (node.Parent is not ArgumentSyntax arg || arg.Parent is not ArgumentListSyntax list) return false;
        int index = list.Arguments.IndexOf(arg);
        var bound = model?.GetOperation(arg) as Microsoft.CodeAnalysis.Operations.IArgumentOperation;
        if (bound?.Parameter != null) index = bound.Parameter.Ordinal;
        else if (arg.NameColon != null)
        {
            string name = arg.NameColon.Name.Identifier.ValueText;
            string owner = list.Parent is InvocationExpressionSyntax inv && inv.Expression is MemberAccessExpressionSyntax ma ? ShortName(ma.Expression.ToString()) + "." + ma.Name.Identifier.ValueText : "";
            if (!Methods.TryGetValue(owner, out var namedPositions) || name != (owner.EndsWith(".Window") ? "text" : owner == "ScreenMessages.PostScreenMessage" ? "message" : "text")) return false;
            index = namedPositions[0];
        }
        else if (list.Arguments.Any(a => a.NameColon != null) && bound == null) return false;
        if (list.Parent is ObjectCreationExpressionSyntax creation)
        {
            string type = ShortName(creation.Type.ToString());
            var symbol = model?.GetSymbolInfo(creation).Symbol as IMethodSymbol;
            if (symbol != null) type = symbol.ContainingType.Name;
            bool builtin = type == "GUIContent" && index <= 1 && (symbol == null || symbol.ContainingNamespace.ToDisplayString() == "UnityEngine");
            return symbol == null ? LocalizationRules.Decide("method", type + ".ctor:" + index, builtin, force) : SemanticMethodRule(symbol, bound?.Parameter, index, builtin, force);
        }
        if (list.Parent is not InvocationExpressionSyntax call) return false;
        string method = call.Expression is MemberAccessExpressionSyntax member ? ShortName(member.Expression.ToString()) + "." + member.Name.Identifier.ValueText : "";
        var resolved = model?.GetSymbolInfo(call).Symbol as IMethodSymbol;
        if (resolved != null)
        {
            method = resolved.ContainingType.Name + "." + resolved.Name;
            bool builtin = Methods.ContainsKey(method) && (resolved.ContainingNamespace.ToDisplayString() == "UnityEngine" || method == "ScreenMessages.PostScreenMessage" && resolved.ContainingNamespace.IsGlobalNamespace);
            return SemanticMethodRule(resolved, bound?.Parameter, index, builtin && Methods[method].Contains(index), force);
        }
        if (method.Length == 0) return false;
        return LocalizationRules.Decide("method", method + ":" + index, Methods.TryGetValue(method, out var positions) && positions.Contains(index), force);
    }
    private static bool SemanticMethodRule(IMethodSymbol method, IParameterSymbol? parameter, int index, bool builtin, bool force)
    {
        var original = method.ReducedFrom ?? method;
        string name = original.MethodKind == MethodKind.Constructor ? "ctor" : original.Name;
        string type = original.ContainingType.ToDisplayString();
        string shortName = original.ContainingType.Name + "." + name;
        string full = type + "." + name;
        string signature = full + "(" + string.Join(",", original.Parameters.Select(p => p.Type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat).Replace("global::", ""))) + ")";
        var targets = new List<string> { shortName + ":" + index, full + ":" + index, signature + ":" + index };
        if (parameter != null)
        {
            targets.Add(full + ":" + parameter.Name);
            targets.Add(signature + ":" + parameter.Name);
        }
        return LocalizationRules.DecideMany("method", targets, builtin, force);
    }
    private static bool TryInterpolation(InterpolatedStringExpressionSyntax node, out string value, List<string> args)
    {
        value = "";
        // Comments inside holes are left for manual review.
        if (node.DescendantTrivia().Any(t => t.IsKind(SyntaxKind.SingleLineCommentTrivia) || t.IsKind(SyntaxKind.MultiLineCommentTrivia))) return false;
        var builder = new StringBuilder();
        foreach (var part in node.Contents)
        {
            if (part is InterpolatedStringTextSyntax segment)
            {
                string segmentText = node.StringStartToken.Text.Contains("\"\"\"") ? segment.TextToken.ValueText : segment.TextToken.ValueText.Replace("{{", "{").Replace("}}", "}");
                if (segmentText.Contains("<<")) return false;
                AppendLiteral(builder, args, segmentText.Replace("\r\n", "\n"));
            }
            else if (part is InterpolationSyntax hole)
            {
                // Retain C# interpolation semantics, including formatting, alignment and culture.
                string start = node.StringStartToken.Text;
                if (start.Contains("\"\"\"") && !start.Contains('\n') && !start.Contains('\r'))
                    args.Add(start + hole.ToString() + node.StringEndToken.Text);
                else if (start.Contains("\"\"\""))
                    args.Add(new string('$', start.TakeWhile(c => c == '$').Count()) + new string('"', start.Count(c => c == '"')) + hole.ToString() + new string('"', start.Count(c => c == '"')));
                else args.Add(start + hole.ToString() + "\"");
                builder.Append("<<").Append(args.Count).Append(">>");
            }
        }
        value = builder.ToString();
        return args.Count > 0;
    }

    private static bool TryConcatenation(BinaryExpressionSyntax node, SemanticModel? model, out string value, List<string> args)
    {
        value = "";
        if (model == null || !node.IsKind(SyntaxKind.AddExpression) || node.DescendantTrivia().Any(t => t.IsKind(SyntaxKind.SingleLineCommentTrivia) || t.IsKind(SyntaxKind.MultiLineCommentTrivia))) return false;
        var builder = new StringBuilder();
        bool Visit(ExpressionSyntax expression)
        {
            if (model.GetConstantValue(expression) is { HasValue: true, Value: string text })
            { if (text.Contains("<<")) return false; AppendLiteral(builder, args, text); return true; }
            if (expression is BinaryExpressionSyntax binary && binary.IsKind(SyntaxKind.AddExpression) &&
                model.GetOperation(binary) is Microsoft.CodeAnalysis.Operations.IBinaryOperation operation &&
                operation.OperatorMethod == null && operation.Type?.SpecialType == SpecialType.System_String)
                return Visit(binary.Left) && Visit(binary.Right);
            // Primitive operands use the original concatenation conversion; custom ToString is excluded.
            var type = model.GetTypeInfo(expression).Type;
            if (type == null || type.TypeKind == TypeKind.Dynamic || type.IsRefLikeType || type.TypeKind == TypeKind.Pointer) return false;
            if (type.SpecialType == SpecialType.System_String) args.Add("(" + expression.ToString() + ") ?? string.Empty");
            else if (IsPrimitive(type) || type.TypeKind == TypeKind.Enum) args.Add("(\"\" + (" + expression.ToString() + "))");
            else return false;
            builder.Append("<<").Append(args.Count).Append(">>");
            return true;
        }
        if (model.GetOperation(node) is not Microsoft.CodeAnalysis.Operations.IBinaryOperation rootOp || rootOp.OperatorMethod != null || rootOp.Type?.SpecialType != SpecialType.System_String || !Visit(node)) { args.Clear(); return false; }
        value = builder.ToString(); return args.Count > 0;
    }

    // Literal braces are passed as arguments rather than written into ConfigNode values.
    private static void AppendLiteral(StringBuilder builder, List<string> args, string text)
    {
        foreach (char c in text)
        {
            if (c is '{' or '}') { args.Add(Quote(c.ToString())); builder.Append("<<").Append(args.Count).Append(">>"); }
            else builder.Append(c);
        }
    }

    private static bool IsPrimitive(ITypeSymbol type) => type.SpecialType is
        SpecialType.System_String or SpecialType.System_Boolean or SpecialType.System_Char or
        SpecialType.System_Byte or SpecialType.System_SByte or SpecialType.System_Int16 or SpecialType.System_UInt16 or
        SpecialType.System_Int32 or SpecialType.System_UInt32 or SpecialType.System_Int64 or SpecialType.System_UInt64 or
        SpecialType.System_Single or SpecialType.System_Double or SpecialType.System_Decimal;

    private static bool TryComposite(InvocationExpressionSyntax call, SemanticModel? model, out string value, List<string> args)
    {
        value = "";
        if (model?.GetSymbolInfo(call).Symbol is not IMethodSymbol method || method.Name != "Format" ||
            method.ContainingType.SpecialType != SpecialType.System_String) return false;
        var input = call.ArgumentList.Arguments;
        if (input.Count < 2 || input.Any(a => a.NameColon != null || a.RefKindKeyword.RawKind != 0) ||
            call.DescendantTrivia().Any(t => t.IsDirective || t.IsKind(SyntaxKind.SingleLineCommentTrivia) || t.IsKind(SyntaxKind.MultiLineCommentTrivia))) return false;
        // Symbol identity is independent of nullable annotations in display strings.
        var firstParameterType = method.Parameters[0].Type;
        bool provider = firstParameterType is INamedTypeSymbol providerType &&
            providerType.MetadataName == "IFormatProvider" &&
            providerType.ContainingNamespace.ToDisplayString() == "System" &&
            providerType.TypeKind == TypeKind.Interface;
        int offset = provider ? 1 : 0;
        if (method.Parameters.Length <= offset || method.Parameters[offset].Type.SpecialType != SpecialType.System_String ||
            method.Parameters.Skip(offset + 1).Any(p => p.Type.SpecialType != SpecialType.System_Object && !(p.IsParams && p.Type is IArrayTypeSymbol a && a.ElementType.SpecialType == SpecialType.System_Object))) return false;
        if (input.Count <= offset + 1 || model.GetConstantValue(input[offset].Expression) is not { HasValue: true, Value: string format } || format.Contains("<<")) return false;
        // Custom providers may have observable GetFormat/Format calls. Only known invariant culture is safe.
        if (provider && (model.GetSymbolInfo(input[0].Expression).Symbol is not IPropertySymbol prop ||
            prop.Name != "InvariantCulture" || prop.ContainingType.ToDisplayString() != "System.Globalization.CultureInfo")) return false;
        var operands = input.Skip(offset + 1).Select(a => a.Expression).ToList();
        if (method.Parameters.Last().IsParams && operands.Count == 1)
        {
            if (operands[0] is ArrayCreationExpressionSyntax array && array.Initializer != null && array.Type.RankSpecifiers.All(r => r.Sizes.All(z => z is OmittedArraySizeExpressionSyntax))) operands = array.Initializer.Expressions.ToList();
            else if (operands[0] is ImplicitArrayCreationExpressionSyntax implicitArray && model.GetTypeInfo(implicitArray).Type is IArrayTypeSymbol ia && ia.ElementType.SpecialType == SpecialType.System_Object) operands = implicitArray.Initializer.Expressions.ToList();
            else if (model.GetTypeInfo(operands[0]).Type is IArrayTypeSymbol) return false;
        }
        if (operands.Count == 0 || operands.Any(e => !IsStableFormatOperand(e, model))) return false;
        // Validate the complete format using the framework parser, then scan literal and hole segments.
        try { if (System.Text.CompositeFormat.Parse(format).MinimumArgumentCount > operands.Count) return false; }
        catch (FormatException) { return false; }
        var builder = new StringBuilder();
        var slots = new List<(int Index, string Format)>();
        var pieces = new List<(string Text, int Slot)>();
        var regex = new System.Text.RegularExpressions.Regex(@"\G\{([0-9]+)(, *-?[0-9]+ *)?(:[^{}]*)?\}");
        for (int i = 0; i < format.Length;)
        {
            char c = format[i];
            if ((c == '{' || c == '}') && i + 1 < format.Length && format[i+1] == c)
            { pieces.Add((c.ToString(), -1)); i += 2; continue; }
            if (c == '{')
            {
                var m = regex.Match(format, i);
                if (!m.Success || !int.TryParse(m.Groups[1].Value, out int index) || index >= operands.Count) return false;
                string single = "{0" + m.Groups[2].Value + m.Groups[3].Value + "}";
                int slot = slots.IndexOf((index, single));
                if (slot < 0) { slot = slots.Count; slots.Add((index, single)); }
                pieces.Add(("", slot)); i += m.Length; continue;
            }
            if (c == '}') return false;
            pieces.Add((c.ToString(), -1)); i++;
        }
        if (slots.Count == 0) return false;
        // Stable primitive/local operands can be read more than once without observable side effects.
        // Sort by original argument index to retain existing placeholder numbering.
        var order = Enumerable.Range(0, slots.Count).OrderBy(i => slots[i].Index).ToArray();
        var mapping = new int[slots.Count];
        foreach (int slot in order)
        {
            var entry = slots[slot];
            args.Add("string.Format(" + (provider ? "global::System.Globalization.CultureInfo.InvariantCulture, " : "") + Quote(entry.Format) + ", (object)(" + operands[entry.Index].ToString() + "))");
            mapping[slot] = args.Count;
        }
        foreach (var piece in pieces)
            if (piece.Slot < 0) AppendLiteral(builder, args, piece.Text);
            else builder.Append("<<").Append(mapping[piece.Slot]).Append(">>");
        value = builder.ToString(); return true;
    }

    private static bool IsStableFormatOperand(ExpressionSyntax expression, SemanticModel model)
    {
        var type = model.GetTypeInfo(expression).Type;
        return type != null && (IsPrimitive(type) || type.TypeKind == TypeKind.Enum) &&
            (expression is LiteralExpressionSyntax || model.GetSymbolInfo(expression).Symbol is ILocalSymbol { RefKind: RefKind.None } or IParameterSymbol { RefKind: RefKind.None });
    }

    internal static IEnumerable<(string Text, int Line)> References(string path)
    {
        var tree = Parse(File.ReadAllText(path), path);
        foreach (var node in tree.GetRoot().DescendantNodes().OfType<LiteralExpressionSyntax>())
            if (node.IsKind(SyntaxKind.StringLiteralExpression))
                yield return (node.Token.ValueText, tree.GetLineSpan(node.Span).StartLinePosition.Line + 1);
    }
}
