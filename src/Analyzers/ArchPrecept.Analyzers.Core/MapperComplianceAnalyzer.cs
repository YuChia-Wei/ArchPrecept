using System;
using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace ArchPrecept.Analyzers.Core;

/// <summary>
/// 分別檢查物件對應器是否宣告為靜態類別，以及是否引用儲存庫、使用案例或處理常式。
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class MapperComplianceAnalyzer : DiagnosticAnalyzer
{
    /// <summary>建立物件對應器分析器。每次編譯依設定辨識負責資料轉換的型別。</summary>
    public MapperComplianceAnalyzer() { }

    /// <summary>
    /// 列出對應器未宣告為靜態類別及引用不允許的相依型別時可回報的診斷。
    /// </summary>
    /// <value>APDDD1007 檢查靜態宣告，APDDD1008 檢查對應器的相依型別。兩條規則可以分別啟用。</value>
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics =>
        ImmutableArray.Create(
            RuleDescriptors.MapperMustBeStatic,
            RuleDescriptors.MapperForbiddenDependency);

    /// <summary>
    /// 註冊類別、結構及其記錄型別的宣告檢查，允許並行執行並略過工具產生的程式碼。
    /// </summary>
    /// <param name="context">Roslyn 提供的分析註冊環境，用來指定要檢查的宣告或操作。</param>
    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterSyntaxNodeAction(AnalyzeMapper, SyntaxKind.ClassDeclaration, SyntaxKind.RecordDeclaration, SyntaxKind.StructDeclaration, SyntaxKind.RecordStructDeclaration);
    }

    /// <summary>
    /// 檢查對應器的靜態宣告和內部的型別參考。即使宣告為靜態，仍會檢查相依型別。巢狀型別依自己的角色另行判斷。
    /// </summary>
    private static void AnalyzeMapper(SyntaxNodeAnalysisContext context)
    {
        var declaration = (TypeDeclarationSyntax)context.Node;
        var mapperSymbol = context.SemanticModel.GetDeclaredSymbol(declaration, context.CancellationToken);
        if (mapperSymbol is null || !RoleClassifier.For(context.Compilation, context.Options).Is(mapperSymbol, "mapper"))
        {
            return;
        }

        if (!mapperSymbol.IsStatic)
        {
            DiagnosticReporting.Report(context,
                RuleDescriptors.MapperMustBeStatic,
                declaration.Identifier.GetLocation(),
                mapperSymbol.Name);
        }

        foreach (var typeSyntax in declaration.DescendantNodes(node => node == declaration || node is not TypeDeclarationSyntax).OfType<TypeSyntax>())
        {
            var type = context.SemanticModel.GetTypeInfo(typeSyntax, context.CancellationToken).Type;
            if (type is null || !(RoleClassifier.For(context.Compilation, context.Options).Is(type, "repository") || RoleClassifier.For(context.Compilation, context.Options).Is(type, "use-case") || RoleClassifier.For(context.Compilation, context.Options).Is(type, "handler")))
            {
                continue;
            }

            DiagnosticReporting.Report(context,
                RuleDescriptors.MapperForbiddenDependency,
                typeSyntax.GetLocation(),
                mapperSymbol.Name,
                type.Name);
        }
    }

}
