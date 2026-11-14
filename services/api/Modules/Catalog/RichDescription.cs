using System.Net;
using System.Text;
using System.Text.Json;
using TheRipplers.Api.Domain;

namespace TheRipplers.Api.Modules.Catalog;

// A small server-side schema for Tiptap/ProseMirror JSON. HTML is derived, never accepted.
public static class RichDescription
{
    public sealed record Result(string? Document, string Text, string Html);
    public static Result Parse(string? json, string fallback = "")
    {
        if (string.IsNullOrWhiteSpace(json)) return new(null, fallback, WebUtility.HtmlEncode(fallback).Replace("\n", "<br>"));
        if (json.Length > 300000) throw Invalid();
        try
        {
            using var document = JsonDocument.Parse(json, new JsonDocumentOptions { MaxDepth = 32 });
            var text = new StringBuilder(); var html = new StringBuilder(); var count = 0;
            void Node(JsonElement node, int depth, string parent)
            {
                if (++count > 5000 || depth > 16 || node.ValueKind != JsonValueKind.Object) throw Invalid();
                var type = node.GetProperty("type").GetString() ?? "";
                if (depth == 0 && type != "doc" || depth > 0 && type == "doc") throw Invalid();
                foreach (var prop in node.EnumerateObject()) if (prop.Name is not ("type" or "attrs" or "content" or "text" or "marks")) throw Invalid();
                if (type == "text")
                {
                    var value = node.GetProperty("text").GetString() ?? ""; text.Append(value);
                    var rendered = WebUtility.HtmlEncode(value);
                    if (node.TryGetProperty("marks", out var marks))
                    {
                        if (marks.GetArrayLength() > 5) throw Invalid();
                        foreach (var mark in marks.EnumerateArray())
                        {
                            var tag = mark.GetProperty("type").GetString() switch { "bold" => "strong", "italic" => "em", "underline" => "u", "link" => "a", _ => throw Invalid() };
                            var attrs = "";
                            if (tag == "a")
                            {
                                var href = mark.GetProperty("attrs").GetProperty("href").GetString();
                                if (href?.Length > 2000 || !Uri.TryCreate(href, UriKind.Absolute, out var uri) || uri.Scheme != "https" || uri.UserInfo.Length != 0) throw Invalid();
                                attrs = " href=\"" + WebUtility.HtmlEncode(uri.AbsoluteUri) + "\" rel=\"noopener noreferrer\"";
                            }
                            rendered = $"<{tag}{attrs}>{rendered}</{tag}>";
                        }
                    }
                    html.Append(rendered); return;
                }
                var tagName = type switch
                {
                    "doc" => "", "paragraph" => "p", "bulletList" => "ul", "orderedList" => "ol", "listItem" => "li", "blockquote" => "blockquote", "hardBreak" => "br",
                    "heading" => node.GetProperty("attrs").GetProperty("level").GetInt32() switch { 2 => "h2", 3 => "h3", _ => throw Invalid() }, _ => throw Invalid()
                };
                if (type == "listItem" && parent is not ("bulletList" or "orderedList")) throw Invalid();
                if (tagName.Length > 0) html.Append('<').Append(tagName).Append('>');
                if (node.TryGetProperty("content", out var content)) foreach (var child in content.EnumerateArray()) Node(child, depth + 1, type);
                if (tagName.Length > 0 && tagName != "br") html.Append("</").Append(tagName).Append('>');
                if (type is "paragraph" or "heading" or "hardBreak" or "listItem") text.Append('\n');
                if (text.Length > 50000) throw Invalid();
            }
            Node(document.RootElement, 0, "");
            return new(document.RootElement.GetRawText(), text.ToString().Trim(), html.ToString());
        }
        catch (Exception error) when (error is JsonException or InvalidOperationException or KeyNotFoundException or FormatException)
        { throw Invalid(); }
    }
    private static DomainException Invalid() => new(400, "Description must be a supported editor document with safe HTTPS links (maximum 50,000 text characters).");
}
