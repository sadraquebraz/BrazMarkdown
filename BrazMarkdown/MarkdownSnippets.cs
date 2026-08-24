using System.Linq;

namespace BrazMarkdown;

internal sealed record SlashCommand(string Label, string Description, string Keywords, string InsertText, int CaretOffsetFromEnd = 0)
{
    public bool Matches(string query)
    {
        if (string.IsNullOrEmpty(query)) return true;
        var q = query.Trim().ToLowerInvariant();
        if (Label.ToLowerInvariant().Contains(q)) return true;
        return Keywords.Split(' ').Any(k => k.StartsWith(q, StringComparison.OrdinalIgnoreCase));
    }
}

internal static class MarkdownSnippets
{
    public static readonly IReadOnlyList<SlashCommand> All = new List<SlashCommand>
    {
        new("Título 1", "Cabeçalho de nível 1", "titulo1 h1 título cabecalho", "# "),
        new("Título 2", "Cabeçalho de nível 2", "titulo2 h2 título cabecalho", "## "),
        new("Título 3", "Cabeçalho de nível 3", "titulo3 h3 título cabecalho", "### "),
        new("Negrito", "Texto em **negrito**", "negrito bold forte", "****", 2),
        new("Itálico", "Texto em _itálico_", "italico italic", "__", 1),
        new("Tachado", "Texto ~~tachado~~", "tachado strikethrough riscado", "~~~~", 2),
        new("Código inline", "Trecho de `código`", "codigo inline code", "``", 1),
        new("Bloco de código", "Bloco de código multi-linha", "bloco codigo code block", "```\n\n```", 4),
        new("Citação", "Bloco de citação", "citacao quote", "> "),
        new("Lista com marcadores", "Lista não ordenada", "lista bullet marcadores", "- "),
        new("Lista numerada", "Lista ordenada", "lista numerada numbered ordenada", "1. "),
        new("Lista de tarefas", "Checklist com caixas de seleção", "tarefa todo checklist task", "- [ ] "),
        new("Link", "Link para uma URL", "link url hyperlink", "[]()", 3),
        new("Imagem", "Imagem via URL", "imagem image", "![]()", 3),
        new("Tabela", "Tabela com duas colunas", "tabela table", "| Coluna 1 | Coluna 2 |\n| --- | --- |\n|  |  |"),
        new("Linha horizontal", "Linha divisória", "linha horizontal hr divisor separador", "---\n"),
    };
}
