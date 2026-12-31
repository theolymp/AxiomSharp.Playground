using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace AxiomPlayground.Engine;

/// <summary>
/// Gives <c>var x = Var.New();</c> the name of the variable it is assigned to, as the library's source generator does in a
/// project: <c>Var.New</c>, <c>scope.Variable</c>, <c>scope.Indexed</c> and every method marked <c>[CapturesName]</c> get the
/// name as an argument unless the call passes one. Unlike the generator it also names the elements of a tuple
/// (<c>var (r, theta) = (Var.New(), Var.New());</c>). It rewrites the call instead of intercepting it; nothing is
/// inserted across lines.
/// </summary>
internal static class NameCapture
{
    private const string Expressions = "AxiomSharp.Core.Expressions.";

    /// <summary>The tree with the names filled in, or <paramref name="tree"/> itself if there is nothing to name.</summary>
    public static SyntaxTree Apply(Compilation compilation, SyntaxTree tree)
    {
        SemanticModel? model = null;
        var calls = new Dictionary<InvocationExpressionSyntax, Func<InvocationExpressionSyntax, InvocationExpressionSyntax>>();
        foreach (var call in tree.GetRoot().DescendantNodes().OfType<InvocationExpressionSyntax>())
        {
            if (call.Expression is not MemberAccessExpressionSyntax || DeclaredName(call) is not { } name || name == "_") continue;
            model ??= compilation.GetSemanticModel(tree);
            if (model.GetSymbolInfo(call).Symbol is IMethodSymbol method && Named(call, method, name) is { } named) calls[call] = named;
        }
        if (calls.Count == 0) return tree;
        // applied to the rewritten node, which may hold named calls of its own (inside a lambda among the arguments)
        var root = tree.GetRoot().ReplaceNodes(calls.Keys, (original, rewritten) => calls[original](rewritten));
        return tree.WithRootAndOptions(root, tree.Options);
    }

    private static Func<InvocationExpressionSyntax, InvocationExpressionSyntax>? Named(InvocationExpressionSyntax call, IMethodSymbol method, string name)
    {
        var literal = SyntaxFactory.LiteralExpression(SyntaxKind.StringLiteralExpression, SyntaxFactory.Literal(name));
        var arguments = call.ArgumentList.Arguments;
        var parameters = method.Parameters;
        if (method.GetAttributes().Any(a => a.AttributeClass?.ToDisplayString() == Expressions + "CapturesNameAttribute"))
        {
            var target = parameters.FirstOrDefault(p => p.Name == "name" && p.Type.SpecialType == SpecialType.System_String && p.IsOptional);
            if (target is null || method.IsExtensionMethod
                || arguments.Where((a, i) => a.NameColon is null ? i == target.Ordinal : a.NameColon.Name.Identifier.ValueText == "name").Any())
                return null;
            var last = SyntaxFactory.Argument(literal).WithNameColon(SyntaxFactory.NameColon("name"));
            return c => c.WithArgumentList(c.ArgumentList.AddArguments(last));
        }

        var type = method.ContainingType.ToDisplayString();
        bool domainOnly = parameters.Length == 1 && parameters[0].Type.Name == "Domain";
        if (arguments.Count > 1 || !(parameters.Length == 0 || domainOnly)) return null;
        var first = SyntaxFactory.Argument(literal);
        if (type == Expressions + "Var" && method.Name == "New")
            return c => c.WithArgumentList(c.ArgumentList.WithArguments(c.ArgumentList.Arguments.Insert(0, first)));
        if (type != Expressions + "SymbolScope" || method.IsStatic) return null;
        if (method.Name == "Variable")
            return c => Rename(c, "Fresh").WithArgumentList(c.ArgumentList.WithArguments(c.ArgumentList.Arguments.Insert(0, first)));
        if (method.Name != "Indexed") return null;
        return c => c.WithArgumentList(c.ArgumentList.WithArguments(c.ArgumentList.Arguments.Count == 1
            ? SyntaxFactory.SeparatedList([first, c.ArgumentList.Arguments[0].WithNameColon(SyntaxFactory.NameColon("domain"))])
            : SyntaxFactory.SingletonSeparatedList(first)));
    }

    private static InvocationExpressionSyntax Rename(InvocationExpressionSyntax call, string method)
    {
        var member = (MemberAccessExpressionSyntax)call.Expression;
        return call.WithExpression(member.WithName(SyntaxFactory.IdentifierName(method)));
    }

    // var x = …;  field and property initializers;  x = …;  this.x = …;  and the elements of a tuple on either side
    private static string? DeclaredName(ExpressionSyntax value) => value.Parent switch
    {
        EqualsValueClauseSyntax { Parent: VariableDeclaratorSyntax d } => d.Identifier.ValueText,
        EqualsValueClauseSyntax { Parent: PropertyDeclarationSyntax p } => p.Identifier.ValueText,
        AssignmentExpressionSyntax a when a.Right == value => TargetName(a.Left),
        ArgumentSyntax { Parent: TupleExpressionSyntax tuple } argument when Target(tuple) is { } target =>
            TargetName(Element(target, tuple.Arguments.IndexOf(argument))),
        _ => null,
    };

    /// <summary>What the tuple <paramref name="tuple"/> is assigned to, element by element.</summary>
    private static SyntaxNode? Target(TupleExpressionSyntax tuple) => tuple.Parent switch
    {
        AssignmentExpressionSyntax a when a.Right == tuple => a.Left,
        ArgumentSyntax { Parent: TupleExpressionSyntax outer } argument when Target(outer) is { } target =>
            Element(target, outer.Arguments.IndexOf(argument)),
        _ => null,
    };

    private static SyntaxNode? Element(SyntaxNode target, int index) => target switch
    {
        DeclarationExpressionSyntax d => Element(d.Designation, index),
        ParenthesizedVariableDesignationSyntax p when index < p.Variables.Count => p.Variables[index],
        TupleExpressionSyntax t when index < t.Arguments.Count => t.Arguments[index].Expression,
        _ => null,
    };

    private static string? TargetName(SyntaxNode? target) => target switch
    {
        IdentifierNameSyntax id => id.Identifier.ValueText,
        MemberAccessExpressionSyntax m => m.Name.Identifier.ValueText,
        SingleVariableDesignationSyntax s => s.Identifier.ValueText,
        DeclarationExpressionSyntax d => TargetName(d.Designation),
        _ => null,
    };
}
